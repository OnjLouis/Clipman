import ClipmanCore
import Foundation

// Both endpoints are contained in the same signed app. Only the owner opens the database.
enum HistoryCommand: Codable, Sendable, Equatable {
    case ready
    case entriesApplied(sequence: UInt64, count: Int)
    case closed
    case historyHidden(otherWindowsVisible: Bool)
    case showHistory(tab: String?)
    case choose(String, usingEnter: Bool)
    case togglePin(String)
    case delete(String)
    case edit(String, name: String, text: String)
    case properties(String, name: String, group: String, text: String, template: Bool,
                    quickCopy: Bool, hotkey: HotkeyDescriptor?, mode: QuickPasteMode)
    case quickClip(name: String, group: String, text: String, pinned: Bool, template: Bool)
    case copy([String])
    case copySelection(String)
    case copyNameAndContent([String])
    case cut([String])
    case push([String])
    case move([String], direction: Int, visibleIDs: [String])
    case paste(after: String?, richText: Bool)
    case saveClipboard
    case importHistory
    case exportHistory
    case websiteTitle(String)
    case cleanTracking([String])
    case cleanForSharing([String])
    case normalizeLineEndings([String], style: LineEndingStyle)
    case setGroup(String, ids: [String])
    case chooseFiles([String])
    case toggleFilePin(String)
    case deleteFile(String)
    case copyFilePaths([String])
    case goToFile(String)
    case moveFiles([String], direction: Int)
    case clearFiles
    case removeUnavailableFiles
    case tab(String)
    case tabOrder([String])
    case sort(String, fileHistory: Bool)
    case toggleSortDirection(fileHistory: Bool)
    case groupFilter(String)
    case deviceFilter(String)
    case disableDeletionConfirmation
    case captureHotkey(Bool)
    case preferences
    case savePreferences(PreferencesPayload, password: String?)
    case syncRules
    case saveSyncRules(SyncRulesDocument)
    case manual
    case updateCheck
    case projectPage
    case diagnostics
    case secrets
    case secretsClosed
    case secretDetails(String, request: UUID)
    case saveSecret(SecretEntry, request: UUID)
    case deleteSecret(String, request: UUID)
    case quickPasteSecret(String)
    case versionHistory
    case contact
    case settingsFolder
    case donate
    case about
    case toggleMonitoring
    case quitClipman
}

enum HistoryEvent: Codable, Sendable {
    case configuration(HistoryConfiguration)
    case entries(HistoryEntries)
    case files([FileClipboardEvent])
    case status(String)
    case feedback(String)
    case show(tab: String?)
    case hide
    case quickClip(closeAfter: Bool)
    case preferences(PreferencesPresentation)
    case preferencesSaved(Bool)
    case syncRules(SyncRulesPresentation)
    case syncRulesSaved(String?)
    case notice(title: String, message: String)
    case secrets([SecretSummary])
    case closeSecrets
    case secretDetails(SecretEntry?, request: UUID)
    case secretResult([SecretSummary], error: String?, request: UUID)
}

struct HistoryConfiguration: Codable, Sendable, Equatable {
    let textSort: String
    let textDescending: Bool
    let fileSort: String
    let fileDescending: Bool
    let legacyTab: Int
    let tab: String
    let order: [String]
    let links: Bool
    let richText: Bool
    let group: String
    let filter: String
    let device: String
    let confirmation: Bool
    let showHistory: HotkeyDescriptor
    let toggleMonitoring: HotkeyDescriptor
    let saveClipboard: HotkeyDescriptor?
    let quickClip: HotkeyDescriptor?
    let copies: [String: HotkeyDescriptor]
    let pasteModes: [String: String]

    init(settings: ClipmanSettings) {
        textSort = settings.sortMode
        textDescending = settings.sortDescending
        fileSort = settings.fileHistorySortMode
        fileDescending = settings.fileHistorySortDescending
        legacyTab = settings.lastSelectedTab
        tab = settings.lastSelectedHistoryTab
        order = settings.historyTabOrder
        links = settings.linksHistoryEnabled
        richText = settings.richTextHistoryEnabled
        group = settings.groupFilter
        filter = settings.historyFilterType
        device = settings.deviceFilter
        confirmation = settings.confirmDeletions
        showHistory = settings.showHistoryHotkey
        toggleMonitoring = settings.toggleMonitoringHotkey
        saveClipboard = settings.saveCurrentClipboardHotkey
        quickClip = settings.quickClipHotkey
        copies = settings.quickCopyHotkeys
        pasteModes = settings.quickPasteModes
    }
}

struct HistoryEntries: Codable, Sendable, Equatable {
    let sequence: UInt64
    let order: [String]
    let changed: [ClipEntry]

    init(sequence: UInt64, current: [ClipEntry], previous: [String: ClipEntry]) {
        self.sequence = sequence
        order = current.map(\.Id)
        changed = current.filter { previous[$0.Id] != $0 }
    }

    func applying(to previous: [String: ClipEntry]) -> [ClipEntry]? {
        var entries = previous
        for entry in changed { entries[entry.Id] = entry }
        var ordered: [ClipEntry] = []
        ordered.reserveCapacity(order.count)
        for id in order {
            guard let entry = entries.removeValue(forKey: id) else { return nil }
            ordered.append(entry)
        }
        return ordered
    }
}

struct SecretSummary: Codable, Sendable, Equatable {
    let id: String
    let name: String
    let hotkey: String

    init(_ secret: SecretEntry) {
        id = secret.Id
        name = secret.Name
        hotkey = secret.Hotkey
    }

    var displayEntry: SecretEntry {
        SecretEntry(Id: id, Name: name, Hotkey: hotkey)
    }
}

// ClipmanSettings deliberately omits credentials on disk. Carry the token separately
// in both directions on the private pipe between the owner and Preferences.
struct PreferencesPayload: Codable, Sendable, Equatable {
    private let values: ClipmanSettings
    private let token: String

    init(_ settings: ClipmanSettings) {
        var values = settings
        values.serverToken = ""
        self.values = values
        token = settings.serverToken
    }

    var settings: ClipmanSettings {
        var result = values
        result.serverToken = token
        return result
    }
}

struct PreferencesPresentation: Codable, Sendable {
    let payload: PreferencesPayload
    let encrypted: Bool
    let rememberedPasswordExists: Bool
    let passwordAvailable: Bool
}

struct SyncRulesPresentation: Codable, Sendable {
    let deviceName: String
    let readOnly: Bool
    let document: SyncRulesDocument?
    let subscribedKeys: [String]?
}
