import Foundation
import Observation
import Security

/// 使用者的設定。每家廠商各記一份，換來換去不用重貼鑰匙。
@Observable
final class Settings {
    private let store = UserDefaults.standard
    private(set) var config: LLMConfig

    /// 說話的速度。1 是正常。
    var speechRate: Double {
        didSet { store.set(speechRate, forKey: "speechRate") }
    }

    init() {
        speechRate = store.object(forKey: "speechRate") as? Double ?? 1.25
        config = Self.load(Provider(rawValue: store.string(forKey: "provider") ?? "") ?? .claude, from: store)
    }

    func choose(_ provider: Provider) {
        store.set(provider.rawValue, forKey: "provider")
        config = Self.load(provider, from: store)
    }

    func save(_ newConfig: LLMConfig) {
        if newConfig.key != config.key { Keychain.save(newConfig.key, for: newConfig.provider.rawValue) }
        if newConfig.provider == .custom { store.set(newConfig.baseURL, forKey: "baseURL") }
        store.set(newConfig.model, forKey: "model.\(newConfig.provider.rawValue)")
        config = newConfig
    }

    private static func load(_ provider: Provider, from store: UserDefaults) -> LLMConfig {
        LLMConfig(
            provider: provider,
            baseURL: provider == .custom ? store.string(forKey: "baseURL") ?? "" : provider.baseURL,
            key: Keychain.load(provider.rawValue) ?? "",
            model: store.string(forKey: "model.\(provider.rawValue)") ?? provider.defaultModel
        )
    }
}

/// 鑰匙存在 iPhone 的鑰匙圈（系統內建的密碼保管箱），不會備份到別的手機。
private enum Keychain {
    private static func query(_ account: String) -> [String: Any] {
        [kSecClass as String: kSecClassGenericPassword, kSecAttrService as String: "tw.heycheng.cursortutor.llm", kSecAttrAccount as String: account]
    }

    static func load(_ account: String) -> String? {
        var query = query(account)
        query[kSecReturnData as String] = true
        var result: CFTypeRef?
        guard SecItemCopyMatching(query as CFDictionary, &result) == errSecSuccess, let data = result as? Data else { return nil }
        return String(data: data, encoding: .utf8)
    }

    static func save(_ text: String, for account: String) {
        SecItemDelete(query(account) as CFDictionary)
        let text = text.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !text.isEmpty else { return }
        var item = query(account)
        item[kSecValueData as String] = Data(text.utf8)
        item[kSecAttrAccessible as String] = kSecAttrAccessibleWhenUnlockedThisDeviceOnly
        SecItemAdd(item as CFDictionary, nil)
    }
}
