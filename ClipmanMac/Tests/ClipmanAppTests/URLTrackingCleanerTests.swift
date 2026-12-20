import XCTest
@testable import Clipman

final class URLTrackingCleanerTests: XCTestCase {
    func testBBCTrackingCleanupPreservesOtherParameters() {
        let article = "https://www.bbc.co.uk/news/articles/c6j4rr48158do"
        let tracking = "?at_ptr_name=facebook_page&at_format=link&at_link_origin=BBC_Nottingham"
            + "&at_campaign_type=owned&at_bbc_team=editorial&at_link_id=fixture&at_link_type=web_link"
            + "&at_campaign=Social_Flow&at_medium=social&app-referrer=deep-link"

        XCTAssertEqual(URLTrackingCleaner.cleanText(article + tracking), article)
        XCTAssertEqual(URLTrackingCleaner.cleanForSharing(article + tracking + "&page=2#details"), article + "?page=2#details")
        XCTAssertEqual(URLTrackingCleaner.cleanText("https://bbc.com/news?%41T_medium=social"), "https://bbc.com/news")
        let other = "https://bbc.co.uk.example.com/?at_format=link&app-referrer=deep-link"
        XCTAssertEqual(URLTrackingCleaner.cleanText(other), other)
    }
}
