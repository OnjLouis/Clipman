import Foundation
import XCTest
import ClipmanCore
@testable import Clipman

final class HistoryProcessTests: XCTestCase {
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
