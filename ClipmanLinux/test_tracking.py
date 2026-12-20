import unittest

from clipman import clean_tracking_text


class TrackingTests(unittest.TestCase):
    def test_bbc_tracking_cleanup_preserves_other_parameters(self):
        article = "https://www.bbc.co.uk/news/articles/c6j4rr48158do"
        tracking = (
            "?at_ptr_name=facebook_page&at_format=link&at_link_origin=BBC_Nottingham"
            "&at_campaign_type=owned&at_bbc_team=editorial&at_link_id=fixture&at_link_type=web_link"
            "&at_campaign=Social_Flow&at_medium=social&app-referrer=deep-link"
        )

        self.assertEqual(clean_tracking_text(article + tracking), article)
        self.assertEqual(
            clean_tracking_text(article + tracking + "&page=2#details", sharing=True),
            article + "?page=2#details",
        )
        self.assertEqual(
            clean_tracking_text("https://bbc.com/news?%41T_medium=social"),
            "https://bbc.com/news",
        )
        other = "https://bbc.co.uk.example.com/?at_format=link&app-referrer=deep-link"
        self.assertEqual(clean_tracking_text(other), other)
