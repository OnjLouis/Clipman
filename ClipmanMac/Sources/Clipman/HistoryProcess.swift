import AppKit
import ClipmanCore

@MainActor
final class HistoryProcess {
    private struct Connection {
        let process: Process
        let transport: HistoryProcessTransport<HistoryCommand, HistoryEvent>
        var ready = false
        var closing = false
    }

    static var bundleURL: URL {
        Bundle.main.bundleURL.appendingPathComponent("Contents/Helpers/Clipman History.app")
    }

    private let executable: URL
    private var connection: Connection?
    private var lastEntries: [String: ClipEntry] = [:]
    private var lastOrder: [String] = []
    private var pendingEntries: [ClipEntry]?
    private var awaitingEntries: (sequence: UInt64, count: Int)?
    private var sequence: UInt64 = 0
    private var lastFiles: [FileClipboardEvent]?
    private var lastConfiguration: HistoryConfiguration?
    private var closeRequested = false

    var onReady: (() -> Void)?
    var onCommand: ((HistoryCommand) -> Void)?
    var onExit: (() -> Void)?
    var hasWindowProcess: Bool { connection != nil }
    var isReady: Bool { connection?.ready == true && connection?.closing == false }

    init(executable: URL) {
        self.executable = executable
    }

    func launch() throws {
        guard connection == nil else { return }
        let toWindow = Pipe()
        let fromWindow = Pipe()
        let transport = try HistoryProcessTransport<HistoryCommand, HistoryEvent>(
            input: fromWindow.fileHandleForReading, output: toWindow.fileHandleForWriting
        )
        let process = Process()
        process.executableURL = executable
        process.arguments = ["--clipman-history-process"]
        process.standardInput = toWindow
        process.standardOutput = fromWindow
        process.standardError = FileHandle.nullDevice
        process.terminationHandler = { [weak self] process in
            DispatchQueue.main.async { self?.terminated(process) }
        }
        try process.run()
        connection = Connection(process: process, transport: transport)
        transport.start(onMessage: { [weak self, weak process] message in
            guard let process else { return }
            self?.receive(message, from: process)
        }, onEnd: { [weak self, weak process] in
            guard let process, self?.connection?.process === process else { return }
            // EOF closes the other direction too, so a disconnected window cannot remain open.
            self?.connection?.transport.close()
        })
    }

    func send(_ event: HistoryEvent) {
        guard let connection, connection.ready, !connection.closing else { return }
        connection.transport.send(event)
    }

    func updateEntries(_ entries: [ClipEntry]) {
        guard isReady else { return }
        pendingEntries = entries
        flushEntries()
    }

    private func flushEntries() {
        guard awaitingEntries == nil, let entries = pendingEntries else { return }
        pendingEntries = nil
        sequence += 1
        let delta = HistoryEntries(sequence: sequence, current: entries, previous: lastEntries)
        guard !delta.changed.isEmpty || delta.order != lastOrder else { return }
        lastEntries = Dictionary(entries.map { ($0.Id, $0) }, uniquingKeysWith: { _, newer in newer })
        lastOrder = delta.order
        awaitingEntries = (delta.sequence, delta.order.count)
        send(.entries(delta))
    }

    func updateFiles(_ files: [FileClipboardEvent]) {
        guard isReady, files != lastFiles else { return }
        lastFiles = files
        send(.files(files))
    }

    func updateConfiguration(_ configuration: HistoryConfiguration) {
        guard isReady, configuration != lastConfiguration else { return }
        lastConfiguration = configuration
        send(.configuration(configuration))
    }

    func requestClose() {
        guard connection != nil else { return }
        closeRequested = true
        send(.hide)
    }

    func cancelCloseRequest() {
        closeRequested = false
    }

    func stop() {
        guard let connection else { return }
        self.connection = nil
        lastEntries = [:]
        lastOrder = []
        pendingEntries = nil
        awaitingEntries = nil
        sequence = 0
        lastFiles = nil
        lastConfiguration = nil
        closeRequested = false
        connection.transport.close()
    }

    private func receive(_ command: HistoryCommand, from process: Process) {
        guard let current = connection, current.process === process, !current.closing else { return }
        switch command {
        case .ready:
            guard !current.ready else { return }
            connection?.ready = true
            if closeRequested { send(.hide) }
            else { onReady?() }
        case .closed:
            connection?.closing = true
        case .entriesApplied(let sequence, let count):
            guard let expected = awaitingEntries,
                  expected.sequence == sequence, expected.count == count else { return }
            awaitingEntries = nil
            flushEntries()
        default:
            guard current.ready else { return }
            onCommand?(command)
        }
    }

    private func terminated(_ process: Process) {
        guard let connection, connection.process === process else { return }
        if process.terminationReason == .uncaughtSignal || process.terminationStatus != 0 {
            let reason = process.terminationReason == .uncaughtSignal ? "signal" : "exit"
            RuntimeLogger.write("History window process failed.", details: "\(reason)=\(process.terminationStatus)")
        } else if !connection.closing && !closeRequested {
            RuntimeLogger.write("History window process exited without closing its session.")
        }
        stop()
        onExit?()
    }
}
