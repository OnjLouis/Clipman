import Darwin
import Foundation
import os

@MainActor
final class StandaloneUnlock {
    enum Response {
        case unavailable
        case cancelled
        case accepted(String)
    }

    private struct Request: Encodable {
        let title: String
        let message: String
        let fieldLabel: String?
    }

    private enum Result {
        case pending
        case finished(Data?)
    }

    private let process = Process()

    func run(title: String, message: String, fieldLabel: String?) -> Response {
        let executable = Bundle.main.bundleURL.appendingPathComponent(
            "Contents/Helpers/Clipman Unlock.app/Contents/MacOS/ClipmanUnlock"
        )
        guard FileManager.default.isExecutableFile(atPath: executable.path),
              let request = try? JSONEncoder().encode(Request(title: title, message: message, fieldLabel: fieldLabel))
        else { return .unavailable }

        // Only the two processes can read the pipes used by the dialog.
        let input = Pipe()
        let output = Pipe()
        guard fcntl(input.fileHandleForWriting.fileDescriptor, F_SETNOSIGPIPE, 1) != -1 else {
            return .unavailable
        }
        process.executableURL = executable
        process.standardInput = input
        process.standardOutput = output
        process.standardError = FileHandle.nullDevice
        do {
            try process.run()
            try input.fileHandleForWriting.write(contentsOf: request)
            try input.fileHandleForWriting.close()
        } catch {
            cancel()
            return .unavailable
        }

        let result = OSAllocatedUnfairLock(initialState: Result.pending)
        let child = process
        DispatchQueue.global(qos: .userInitiated).async {
            let reply: Data?
            do {
                reply = try output.fileHandleForReading.readToEnd() ?? Data()
            } catch {
                reply = nil
            }
            child.waitUntilExit()
            result.withLock { $0 = .finished(child.terminationStatus == 0 ? reply : nil) }
        }

        while true {
            switch result.withLock({ $0 }) {
            case .pending:
                _ = RunLoop.current.run(mode: .default, before: Date(timeIntervalSinceNow: 0.05))
            case .finished(nil):
                return .unavailable
            case .finished(let reply?):
                guard !reply.isEmpty else { return .cancelled }
                guard let password = try? JSONDecoder().decode(String.self, from: reply) else { return .unavailable }
                return .accepted(password)
            }
        }
    }

    func cancel() {
        if process.isRunning { process.terminate() }
    }
}
