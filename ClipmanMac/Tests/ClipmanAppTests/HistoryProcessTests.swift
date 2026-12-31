import Foundation
import XCTest
import ClipmanCore
@testable import Clipman

final class HistoryProcessTests: XCTestCase {
    private func roundTrip<T: Codable>(_ value: T) throws -> T {
        let frame = try HistoryFrames.encode(value)
        var offset = 0
        return try XCTUnwrap(HistoryFrames.read(T.self) { count in
            defer { offset += count }
            return frame[offset..<(offset + count)]
        })
    }

    func testImportedServerTokenSurvivesSaveAndReopeningPreferencesOnlyOnPrivatePipe() throws {
        let root = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        defer { try? FileManager.default.removeItem(at: root) }
        let store = SettingsStore(applicationSupportURL: root)
        var settings = try store.load()
        let config = Data(#"{"clipman":"server-connection","version":1,"address":"clipman://localhost:49152","token":"fixture-secret"}"#.utf8)
        let details = try ServerSettingsSanitizer.parseConnectionConfig(config)
        settings.storageMode = "Server"
        settings.serverUrl = details.address
        settings.serverToken = details.token
        settings.rememberDatabasePassword = true
        let command = HistoryCommand.savePreferences(PreferencesPayload(settings), password: "fixture-password")
        guard case let .savePreferences(payload, password) = try roundTrip(command) else {
            return XCTFail("Expected Preferences save")
        }
        let saved = payload.settings
        XCTAssertEqual(password, "fixture-password")
        XCTAssertEqual(saved.serverToken, details.token)
        let keychain = TestKeychain()
        let tokens = ServerTokenStore(keychain: keychain)
        try tokens.save(saved, previous: nil) { try store.save(saved) }
        var restarted = try SettingsStore(applicationSupportURL: root).load()
        XCTAssertTrue(restarted.serverToken.isEmpty)
        restarted.serverToken = try ServerTokenStore(keychain: keychain).load(restarted)
        XCTAssertTrue(ServerStorageClient(serverURL: restarted.serverUrl, token: restarted.serverToken,
                                          databasePassword: try XCTUnwrap(password)).isConfigured)
        let presentation = PreferencesPresentation(payload: PreferencesPayload(restarted), encrypted: true,
                                                  rememberedPasswordExists: true, passwordAvailable: true)
        guard case .preferences(let reopened) = try roundTrip(HistoryEvent.preferences(presentation)) else {
            return XCTFail("Expected Preferences presentation")
        }
        XCTAssertEqual(reopened.payload.settings.serverToken, details.token)
        let disk = try Data(contentsOf: store.settingsURL(for: settings))
        XCTAssertNil(disk.range(of: Data(details.token.utf8)))
        XCTAssertNil(disk.range(of: Data("ServerToken".utf8)))
        XCTAssertTrue(try store.load().serverToken.isEmpty)
        XCTAssertNil(try PropertyListEncoder().encode(settings).range(of: Data(details.token.utf8)))
    }

    private final class TestKeychain: ServerTokenKeychain {
        var items: [String: String] = [:]
        var failWrites = false
        func readPassword(for account: String) throws -> String { items[account] ?? "" }
        func save(password: String, for account: String) throws {
            if failWrites { throw KeychainError.status(-1) }
            items[account] = password
        }
        func delete(for account: String) throws { items[account] = nil }
    }

    func testRejectedTokenAndFailedSavesPreserveWorkingConnection() throws {
        let keychain = TestKeychain()
        let tokens = ServerTokenStore(keychain: keychain)
        var good = ClipmanSettings.defaults(applicationSupport: FileManager.default.temporaryDirectory)
        good.storageMode = "Server"
        good.serverToken = "original"
        try tokens.save(good, previous: nil) {}
        var changed = good
        changed.serverToken = "  "
        XCTAssertThrowsError(try tokens.save(changed, previous: good) { XCTFail("Saved blank token") })
        XCTAssertEqual(try tokens.load(good), "original")
        changed.serverToken = "replacement"
        XCTAssertThrowsError(try tokens.save(changed, previous: good) { throw CocoaError(.fileWriteNoPermission) })
        XCTAssertEqual(try tokens.load(good), "original")
        changed.databasePath += ".new"
        keychain.failWrites = true
        XCTAssertThrowsError(try tokens.save(changed, previous: good) { XCTFail("Saved without Keychain") })
        XCTAssertEqual(try tokens.load(good), "original")
        XCTAssertTrue(try tokens.load(changed).isEmpty)
    }

    func testLegacyTokenIsRemovedFromDiskOnlyAfterKeychainSave() throws {
        let root = FileManager.default.temporaryDirectory.appendingPathComponent(UUID().uuidString)
        defer { try? FileManager.default.removeItem(at: root) }
        let store = SettingsStore(applicationSupportURL: root)
        let file = store.settingsURL(for: try store.load())
        var json = try XCTUnwrap(JSONSerialization.jsonObject(with: Data(contentsOf: file)) as? [String: Any])
        json["ServerToken"] = "legacy-fixture"
        try JSONSerialization.data(withJSONObject: json).write(to: file)
        let keychain = TestKeychain()
        let tokens = ServerTokenStore(keychain: keychain)
        let legacy = try store.load()
        keychain.failWrites = true
        XCTAssertThrowsError(try tokens.save(legacy, previous: nil) { try store.save(legacy) })
        XCTAssertEqual(try store.load().serverToken, "legacy-fixture")
        keychain.failWrites = false
        try tokens.save(legacy, previous: nil) { try store.save(legacy) }
        XCTAssertTrue(try store.load().serverToken.isEmpty)
        XCTAssertEqual(try tokens.load(legacy), "legacy-fixture")
    }

    func testCommandsSurviveFragmentationAndPreserveOrder() throws {
        let first = HistoryCommand.edit("entry", name: "Example", text: "Line 1\nLine 2")
        let second = HistoryCommand.choose("entry", usingEnter: true)
        let stream = try HistoryFrames.encode(first) + HistoryFrames.encode(second)
        var offset = 0
        func read(_ count: Int) -> Data? {
            guard offset < stream.count else { return nil }
            let end = min(offset + min(count, 3), stream.count)
            defer { offset = end }
            return stream[offset..<end]
        }
        XCTAssertEqual(try HistoryFrames.read(HistoryCommand.self, readBytes: read), first)
        XCTAssertEqual(try HistoryFrames.read(HistoryCommand.self, readBytes: read), second)
        XCTAssertNil(try HistoryFrames.read(HistoryCommand.self, readBytes: read))
    }

    func testReadsNoPayloadWhenFrameLengthExceedsLimit() {
        var reads = 0
        XCTAssertThrowsError(try HistoryFrames.read(HistoryCommand.self, limit: 32) { _ in
            reads += 1
            return Data([0, 0, 0, 33])
        }) { error in
            XCTAssertEqual(error as? HistoryFrameError, .invalidLength)
        }
        XCTAssertEqual(reads, 1)
    }

    func testEarlyEOFNeverDecodesAPartialCommand() {
        var packets = [Data([0, 0, 0, 10]), Data([1, 2, 3])]
        XCTAssertThrowsError(try HistoryFrames.read(HistoryCommand.self) { _ in
            packets.isEmpty ? nil : packets.removeFirst()
        }) { error in
            XCTAssertEqual(error as? HistoryFrameError, .incompleteFrame)
        }
    }

    func testHistoryDeltaPreservesOrderChangesAndUnknownFields() throws {
        let unchanged = ClipEntry(Id: "first", Text: "First")
        let old = ClipEntry(Id: "edited", Text: "Before")
        let removed = ClipEntry(Id: "removed", Text: "Removed")
        let previous = [unchanged.Id: unchanged, old.Id: old, removed.Id: removed]
        let edited = ClipEntry(Id: old.Id, Text: "After", unknownFields: ["FutureKey": .null])
        let delta = HistoryEntries(sequence: 2, current: [edited, unchanged], previous: previous)
        XCTAssertEqual(delta.changed, [edited])

        let data = try PropertyListEncoder().encode(HistoryEvent.entries(delta))
        guard case .entries(let decoded) = try PropertyListDecoder().decode(HistoryEvent.self, from: data) else {
            return XCTFail("Expected a history delta")
        }
        XCTAssertEqual(decoded.applying(to: previous), [edited, unchanged])
        XCTAssertNil(decoded.applying(to: [:]))
    }
}
