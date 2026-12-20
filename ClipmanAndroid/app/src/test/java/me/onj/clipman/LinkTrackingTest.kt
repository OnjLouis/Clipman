package me.onj.clipman

import org.junit.Assert.assertEquals
import org.junit.Test

class LinkTrackingTest {
    @Test
    fun removingTrackingPreservesLinkDestinationAndOtherText() {
        val article = "https://www.bbc.co.uk/news/articles/c6j4rr48158do"
        val tracking = "?at_ptr_name=facebook_page&at_format=link&at_link_origin=BBC_Nottingham" +
            "&at_campaign_type=owned&at_bbc_team=editorial&at_link_id=fixture&at_link_type=web_link" +
            "&at_campaign=Social_Flow&at_medium=social&app-referrer=deep-link"
        assertEquals(article, LinkPresentation.removingTracking(article + tracking))
        assertEquals(
            "$article?page=2#details",
            LinkPresentation.removingTracking("$article$tracking&page=2#details")
        )
        assertEquals(
            " https://www.youtube.com/watch?v=abc#chapter link ",
            LinkPresentation.removingTracking(" https://www.youtube.com/watch?utm_source=share&v=abc#chapter link ")
        )
        val other = "https://bbc.co.uk.example.com/?at_format=link&app-referrer=deep-link"
        assertEquals(other, LinkPresentation.removingTracking(other))
        assertEquals("See $article$tracking", LinkPresentation.removingTracking("See $article$tracking"))
    }
}
