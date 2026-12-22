import PhotosUI
import SwiftUI

struct HomeView: View {
    let tutor: Tutor
    @State private var isShowingSettings = false
    @State private var isShowingGuide = false
    @State private var isTyping = false
    @State private var question = ""
    @State private var picked: PhotosPickerItem?
    @FocusState private var isFieldFocused: Bool

    var body: some View {
        VStack(spacing: 14) {
            topBar
            if let picture = tutor.picture {
                MarkedPicture(picture: picture, marks: tutor.marks)
            } else {
                EmptyState(picked: $picked, onGuide: { isShowingGuide = true })
            }
            caption
            if !tutor.next.isEmpty && tutor.state == .idle { suggestions }
            if isTyping { field } else { controls }
        }
        .padding(.horizontal, 16)
        .padding(.bottom, 8)
        .frame(maxWidth: 700)
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(Color.page)
        .sheet(isPresented: $isShowingSettings) { SettingsView(settings: tutor.settings) }
        .sheet(isPresented: $isShowingGuide) { GuideView() }
        .onChange(of: picked) { _, item in
            guard let item else { return }
            Task {
                if let data = try? await item.loadTransferable(type: Data.self), let image = UIImage(data: data) {
                    tutor.receive(image, thenListen: false)
                }
                picked = nil
            }
        }
        .onAppear { if tutor.settings.config.problem != nil && ProcessInfo.processInfo.environment["TUTOR_BASE"] == nil { isShowingSettings = true } }
    }

    private var topBar: some View {
        HStack(spacing: 10) {
            TutorTriangle().fill(Color.brandDeep).frame(width: 24, height: 24)
            Text("游標助教").font(.headline)
            Spacer()
            if tutor.picture != nil {
                Button { tutor.removePicture() } label: { Image(systemName: "xmark").frame(width: 44, height: 44) }
                    .accessibilityLabel("換一張圖")
            }
            Button { isShowingSettings = true } label: { Image(systemName: "gearshape").frame(width: 44, height: 44) }
                .accessibilityLabel("設定")
        }
        .font(.title3)
    }

    @ViewBuilder private var caption: some View {
        if !tutor.caption.isEmpty {
            Text(tutor.caption)
                .font(.title3.weight(.medium))
                .multilineTextAlignment(.center)
                .foregroundStyle(tutor.isProblem ? Color(red: 1, green: 0.6, blue: 0.55) : .white)
                .frame(maxWidth: .infinity, minHeight: 52)
                .accessibilityAddTraits(.updatesFrequently)
        }
    }

    private var suggestions: some View {
        ScrollView(.horizontal, showsIndicators: false) {
            HStack(spacing: 8) {
                ForEach(tutor.next, id: \.self) { text in
                    Button(text) { tutor.ask(text) }
                        .buttonStyle(.bordered)
                        .buttonBorderShape(.capsule)
                        .controlSize(.large)
                }
            }
        }
        .scrollBounceBehavior(.basedOnSize, axes: .horizontal)
    }

    private var controls: some View {
        HStack {
            PhotosPicker(selection: $picked, matching: .screenshots) { Image(systemName: "photo").frame(width: 56, height: 56) }
                .accessibilityLabel("選一張截圖")
            Spacer()
            MainButton(state: tutor.state) { tutor.tapMain() }
            Spacer()
            Button {
                isTyping = true
                isFieldFocused = true
            } label: { Image(systemName: "keyboard").frame(width: 56, height: 56) }
                .accessibilityLabel("用打字問")
        }
        .font(.title2)
        .padding(.horizontal, 12)
    }

    private var field: some View {
        HStack(spacing: 8) {
            Button { isTyping = false } label: { Image(systemName: "mic").frame(width: 44, height: 44) }
                .accessibilityLabel("改用說的")
            TextField("想問什麼？", text: $question)
                .focused($isFieldFocused)
                .submitLabel(.send)
                .onSubmit(send)
                .padding(.horizontal, 16)
                .frame(minHeight: 48)
                .background(Color.card, in: .capsule)
            Button(action: send) { Image(systemName: "arrow.up.circle.fill").font(.largeTitle).frame(width: 44, height: 44) }
                .disabled(question.trimmingCharacters(in: .whitespaces).isEmpty)
                .accessibilityLabel("送出")
        }
    }

    private func send() {
        let text = question.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !text.isEmpty else { return }
        question = ""
        isFieldFocused = false
        tutor.ask(text)
    }
}

/// 還沒有截圖時，教他兩種給圖的方法。
private struct EmptyState: View {
    @Binding var picked: PhotosPickerItem?
    let onGuide: () -> Void

    var body: some View {
        VStack(spacing: 16) {
            Spacer()
            TutorTriangle().fill(Color.brandDeep).frame(width: 72, height: 72).shadow(color: .brandDeep.opacity(0.6), radius: 20)
            Text("給我看你的畫面，我圈給你看").font(.title2.bold()).multilineTextAlignment(.center)
            Text("在別的 App 遇到問題，手機背面敲兩下，就會截圖過來直接問。").foregroundStyle(.secondary).multilineTextAlignment(.center)
            Button(action: onGuide) { Text("教我設定敲兩下").frame(maxWidth: 280) }
                .buttonStyle(.borderedProminent)
                .controlSize(.large)
            PhotosPicker(selection: $picked, matching: .screenshots) { Text("先選一張截圖").frame(maxWidth: 280) }
                .buttonStyle(.bordered)
                .controlSize(.large)
            Spacer()
        }
        .padding(.horizontal, 12)
    }
}

private struct MainButton: View {
    let state: Tutor.State
    let action: () -> Void

    private var look: (color: Color, icon: String, label: String) {
        switch state {
        case .idle: (.brandDeep, "mic.fill", "開始說")
        case .listening: (.red, "arrow.up", "說完了，送出")
        case .thinking: (.purple, "stop.fill", "停止")
        case .speaking: (.green, "stop.fill", "停止")
        }
    }

    var body: some View {
        Button(action: action) {
            Image(systemName: look.icon)
                .font(.system(size: 30, weight: .semibold))
                .foregroundStyle(.white)
                .frame(width: 84, height: 84)
                .background(look.color.gradient, in: .circle)
                .symbolEffect(.pulse, isActive: state == .thinking)
        }
        .buttonStyle(.plain)
        .accessibilityLabel(look.label)
        .animation(.easeOut(duration: 0.2), value: state)
    }
}

/// 游標助教的藍色三角形，像滑鼠游標一樣尖端朝左上。
struct TutorTriangle: Shape {
    func path(in rect: CGRect) -> Path {
        let radius = min(rect.width, rect.height) / 2
        func point(_ x: Double, _ y: Double) -> CGPoint { CGPoint(x: rect.midX + radius * x, y: rect.midY + radius * y) }
        return Path { path in
            path.addLines([point(-0.72, -0.72), point(0.86, -0.06), point(0.08, 0.12), point(-0.1, 0.9)])
            path.closeSubpath()
        }
    }
}
