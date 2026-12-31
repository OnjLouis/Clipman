import Foundation
import Security

protocol ServerTokenKeychain {
    func readPassword(for account: String) throws -> String
    func save(password: String, for account: String) throws
    func delete(for account: String) throws
}

final class KeychainPasswordStore: ServerTokenKeychain {
    private let service: String

    init(service: String = "Clipman.clipdb.password") {
        self.service = service
    }

    func password(for databasePath: String) -> String {
        (try? readPassword(for: databasePath)) ?? ""
    }

    func readPassword(for databasePath: String) throws -> String {
        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: service,
            kSecAttrAccount as String: databasePath,
            kSecReturnData as String: true,
            kSecMatchLimit as String: kSecMatchLimitOne
        ]
        var result: CFTypeRef?
        let status = SecItemCopyMatching(query as CFDictionary, &result)
        if status == errSecItemNotFound { return "" }
        guard status == errSecSuccess else { throw KeychainError.status(status) }
        guard let data = result as? Data, let password = String(data: data, encoding: .utf8)
        else { throw KeychainError.status(errSecDecode) }
        return password
    }

    func hasPassword(for databasePath: String) -> Bool {
        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: service,
            kSecAttrAccount as String: databasePath,
            kSecMatchLimit as String: kSecMatchLimitOne
        ]
        return SecItemCopyMatching(query as CFDictionary, nil) == errSecSuccess
    }

    func save(password: String, for databasePath: String) throws {
        let data = Data(password.utf8)
        let base: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: service,
            kSecAttrAccount as String: databasePath
        ]
        let update: [String: Any] = [kSecValueData as String: data]
        let status = SecItemUpdate(base as CFDictionary, update as CFDictionary)
        if status == errSecSuccess { return }
        if status == errSecItemNotFound {
            var add = base
            add[kSecValueData as String] = data
            let addStatus = SecItemAdd(add as CFDictionary, nil)
            guard addStatus == errSecSuccess else { throw KeychainError.status(addStatus) }
            return
        }
        throw KeychainError.status(status)
    }

    func delete(for databasePath: String) throws {
        let query: [String: Any] = [
            kSecClass as String: kSecClassGenericPassword,
            kSecAttrService as String: service,
            kSecAttrAccount as String: databasePath
        ]
        let status = SecItemDelete(query as CFDictionary)
        guard status == errSecSuccess || status == errSecItemNotFound else {
            throw KeychainError.status(status)
        }
    }
}

enum KeychainError: Error, LocalizedError {
    case status(OSStatus)

    var errorDescription: String? {
        switch self {
        case .status(let status): "Keychain operation failed with status \(status)."
        }
    }
}

struct ServerTokenStore {
    let keychain: ServerTokenKeychain

    private func account(_ settings: ClipmanSettings) -> String {
        "server-token:" + settings.databasePath
    }

    func load(_ settings: ClipmanSettings) throws -> String {
        ServerSettingsSanitizer.cleanToken(try keychain.readPassword(for: account(settings)))
    }

    func save(_ settings: ClipmanSettings, previous: ClipmanSettings?, persist: () throws -> Void) throws {
        let token = ServerSettingsSanitizer.cleanToken(settings.serverToken)
        guard !token.isEmpty || settings.storageMode.caseInsensitiveCompare("Server") != .orderedSame else {
            throw TokenError.missing
        }
        let destination = account(settings)
        if token.isEmpty {
            // Only an explicit clear in the original folder may remove a saved token.
            guard let previous, !previous.serverToken.isEmpty, account(previous) == destination else {
                try persist()
                return
            }
        }
        let original = try keychain.readPassword(for: destination)
        if original != token {
            try write(token, for: destination)
        }
        do {
            try persist()
        } catch {
            if original != token {
                do { try write(original, for: destination) }
                catch { RuntimeLogger.write("Could not restore the previous server token in Keychain.") }
            }
            throw error
        }
        if let previous, account(previous) != destination, !previous.serverToken.isEmpty {
            do { try keychain.delete(for: account(previous)) }
            catch { RuntimeLogger.write("Could not remove the previous server token from Keychain.") }
        }
    }

    private func write(_ token: String, for account: String) throws {
        if token.isEmpty {
            try keychain.delete(for: account)
        } else {
            try keychain.save(password: token, for: account)
        }
    }

    enum TokenError: LocalizedError {
        case missing
        var errorDescription: String? { "Server token is missing. Import the server connection file or enter the token in Preferences." }
    }
}
