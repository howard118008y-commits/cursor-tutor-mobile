import SwiftUI

struct SettingsView: View {
    @Bindable var settings: Settings
    @Environment(\.dismiss) private var dismiss
    @State private var models: [String] = []
    @State private var message: (isGood: Bool, text: String)?
    @State private var isChecking = false

    var body: some View {
        NavigationStack {
            Form {
                Section {
                    Picker("用哪一家", selection: Binding(get: { settings.config.provider }, set: { settings.choose($0); models = []; message = nil })) {
                        ForEach(Provider.allCases) { Text($0.title).tag($0) }
                    }
                    if settings.config.provider == .custom {
                        TextField("網址，例如 https://…/v1", text: field(\.baseURL)).keyboardType(.URL).plainInput()
                    }
                    SecureField(settings.config.provider == .custom ? "鑰匙（沒有就留空）" : "貼上鑰匙", text: field(\.key)).plainInput()
                    if let page = settings.config.provider.keyPage, settings.config.key.isEmpty {
                        Link("還沒有鑰匙？到 \(settings.config.provider.title) 的網站申請", destination: page)
                    }
                    HStack {
                        TextField("模型名稱", text: field(\.model)).plainInput()
                        if !models.isEmpty {
                            Menu("選一個") { ForEach(models, id: \.self) { name in Button(name) { settings.save(with(\.model, name)) } } }
                        }
                    }
                    Button { Task { await check() } } label: {
                        HStack {
                            Text("測試連線")
                            if isChecking { ProgressView().padding(.leading, 6) }
                        }
                    }
                    .disabled(isChecking)
                } header: {
                    Text("模型")
                } footer: {
                    if let message {
                        Text(message.text).foregroundStyle(message.isGood ? Color.brand : .red).font(.callout)
                    } else if settings.config.provider == .custom {
                        Text("任何相容 OpenAI 格式的服務都可以，包括你自己電腦上的 Ollama 或 LM Studio。")
                    } else {
                        Text("費用由你自己的帳號付。")
                    }
                }

                Section("說話速度　\(settings.speechRate, format: .number.precision(.fractionLength(2)))x") {
                    Slider(value: $settings.speechRate, in: 0.75...2, step: 0.25) { Text("說話速度") }
                }

                Section {
                    NavigationLink("設定敲兩下就能問") { GuideSteps().navigationTitle("敲兩下就問") }
                }

                Section("隱私") {
                    Text("只有你按下發問時，才會把那張截圖直接傳給你選的模型廠商，不會經過我們。鑰匙存在這支手機的鑰匙圈。截圖裡有密碼、證件或別人的個資時，請先不要問。")
                        .font(.callout)
                        .foregroundStyle(.secondary)
                }
            }
            .navigationTitle("設定")
            .navigationBarTitleDisplayMode(.inline)
            .toolbar { ToolbarItem(placement: .confirmationAction) { Button("完成") { dismiss() } } }
        }
        .preferredColorScheme(.dark)
    }

    private func with(_ path: WritableKeyPath<LLMConfig, String>, _ value: String) -> LLMConfig {
        var config = settings.config
        config[keyPath: path] = value
        return config
    }

    private func field(_ path: WritableKeyPath<LLMConfig, String>) -> Binding<String> {
        Binding(get: { settings.config[keyPath: path] }, set: { settings.save(with(path, $0)) })
    }

    private func check() async {
        isChecking = true
        message = nil
        defer { isChecking = false }
        do {
            models = try await LLMClient().models(settings.config)
            message = (true, models.isEmpty ? "連上了，但對方沒有給模型清單，請自己打名稱。" : "連上了，有 \(models.count) 個模型可以選。")
        } catch {
            message = (false, error.localizedDescription)
        }
    }
}

private extension View {
    /// 網址、鑰匙這種欄位，不要自動改字。
    func plainInput() -> some View { textInputAutocapitalization(.never).autocorrectionDisabled() }
}
