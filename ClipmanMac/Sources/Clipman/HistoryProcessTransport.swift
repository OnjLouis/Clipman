import ClipmanCore
import Darwin
import Foundation

enum HistoryFrameError: Error, Equatable {
    case invalidLength
    case incompleteFrame
}

enum HistoryFrames {
    private static let headerBytes = 4
    private static let limit = ClipDatabaseFile.maximumEncodedJSONBytes
    private static let readSize = 64 * 1024

    static func encode<Message: Encodable>(_ message: Message, limit: Int = limit) throws -> Data {
        let encoder = PropertyListEncoder()
        encoder.outputFormat = .binary
        let payload = try encoder.encode(message)
        guard !payload.isEmpty, payload.count <= limit, let length = UInt32(exactly: payload.count) else {
            throw HistoryFrameError.invalidLength
        }
        var bigEndian = length.bigEndian
        var frame = withUnsafeBytes(of: &bigEndian) { Data($0) }
        frame.append(payload)
        return frame
    }

    static func read<Message: Decodable>(
        _ type: Message.Type,
        limit: Int = limit,
        readBytes: (Int) throws -> Data?
    ) throws -> Message? {
        guard let header = try readExactly(headerBytes, readBytes: readBytes) else { return nil }
        let count = Int(header.reduce(UInt32(0)) { ($0 << 8) | UInt32($1) })
        guard count > 0, count <= limit else { throw HistoryFrameError.invalidLength }
        guard let payload = try readExactly(count, readBytes: readBytes) else { throw HistoryFrameError.incompleteFrame }
        return try PropertyListDecoder().decode(type, from: payload)
    }

    private static func readExactly(_ count: Int, readBytes: (Int) throws -> Data?) throws -> Data? {
        var buffer = BoundedDataBuffer(maximumBytes: count)
        while buffer.data.count < count {
            let size = min(count - buffer.data.count, readSize)
            guard let data = try readBytes(size), !data.isEmpty else {
                if buffer.data.isEmpty { return nil }
                throw HistoryFrameError.incompleteFrame
            }
            try buffer.append(data)
        }
        return buffer.data
    }
}

@MainActor
final class HistoryProcessTransport<Incoming: Decodable & Sendable, Outgoing: Encodable & Sendable> {
    private let input: FileHandle
    private let output: FileHandle
    private let writer = DispatchQueue(label: "Clipman history messages")
    private var onMessage: ((Incoming) -> Void)?
    private var onEnd: (() -> Void)?

    init(input: FileHandle, output: FileHandle) throws {
        guard fcntl(output.fileDescriptor, F_SETNOSIGPIPE, 1) != -1 else {
            throw POSIXError(POSIXErrorCode(rawValue: errno) ?? .EIO)
        }
        self.input = input
        self.output = output
    }

    func start(onMessage: @escaping (Incoming) -> Void, onEnd: @escaping () -> Void) {
        self.onMessage = onMessage
        self.onEnd = onEnd
        let input = input
        DispatchQueue.global(qos: .userInitiated).async { [weak self] in
            do {
                while let message = try HistoryFrames.read(Incoming.self, readBytes: input.read(upToCount:)) {
                    // Keep at most one message queued while permitting delivery inside an AppKit modal loop.
                    let delivered = DispatchSemaphore(value: 0)
                    RunLoop.main.perform(inModes: [.common, .modalPanel, .eventTracking]) { [weak self] in
                        delivered.signal()
                        MainActor.assumeIsolated { self?.onMessage?(message) }
                    }
                    CFRunLoopWakeUp(CFRunLoopGetMain())
                    delivered.wait()
                }
            } catch {
                // Malformed or interrupted frames end this private session.
            }
            try? input.close()
            DispatchQueue.main.async { [weak self] in self?.finish() }
        }
    }

    func send(_ message: Outgoing) {
        guard onEnd != nil else { return }
        let output = output
        writer.async { [weak self] in
            do {
                try output.write(contentsOf: HistoryFrames.encode(message))
            } catch {
                DispatchQueue.main.async { [weak self] in self?.finish() }
            }
        }
    }

    func close() {
        onMessage = nil
        onEnd = nil
        let output = output
        writer.async { try? output.close() }
    }

    func closeAfterSending(_ completion: @escaping @MainActor @Sendable () -> Void) {
        close()
        writer.async { DispatchQueue.main.async(execute: completion) }
    }

    private func finish() {
        let notify = onEnd
        close()
        notify?()
    }
}
