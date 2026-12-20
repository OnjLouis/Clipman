import unittest

from render_downloads import select_downloads


REPO = "OnjLouis/Clipman"


def release(tag, *names, **fields):
    return {
        "tag_name": tag,
        "draft": False,
        "prerelease": False,
        "assets": [
            {
                "name": name,
                "state": "uploaded",
                "browser_download_url": f"https://github.com/{REPO}/releases/download/{tag}/{name}",
            }
            for name in names
        ],
        **fields,
    }


class DownloadSelectionTests(unittest.TestCase):
    def test_manual_linux_archive_appears_on_the_download_page(self):
        latest = "Clipman-Linux-GUI-3.1.17-linux-x86_64-manual.tar.gz"
        downloads = select_downloads([[
            release("v3.1.17", latest),
            release("v3.1.9", "Clipman-Linux-GUI-3.1.9-linux-x86_64.tar.gz"),
        ]], REPO)
        self.assertEqual(downloads["linux_version"], "3.1.17")
        self.assertEqual(downloads["linux_url"], f"https://github.com/{REPO}/releases/download/v3.1.17/{latest}")

    def test_each_platform_gets_its_own_latest_release(self):
        downloads = select_downloads([
            [release("v3.1.15", "Clipman-3.1.15.zip", "Clipman-Windows-x64-3.1.15.zip",
                     "Clipman-Windows-x64-3.1.15.zip.sig"),
             release("mac-v3.1.15", "Clipman-macOS-3.1.15.zip", "Clipman-macOS-Intel-3.1.15.zip"),
             release("server-v9.0.0", "Clipman-Linux-GUI-9.0.0-linux-x86_64.tar.gz"),
             release("v3.1.8", "Clipman-Linux-GUI-3.1.8-linux-x86_64.tar.gz")],
            [release("v3.1.6", "Clipman-Android-3.1.6.apk"),
             release("v3.1.9", "Clipman-Linux-GUI-3.1.9-linux-x86_64.tar.gz")],
        ], REPO)
        self.assertEqual(downloads["linux_version"], "3.1.9")
        self.assertEqual(downloads["android_version"], "3.1.6")
        self.assertTrue(downloads["windows_url"].endswith("/Clipman-Windows-x64-3.1.15.zip"))
        self.assertTrue(downloads["mac_intel_url"].endswith("/Clipman-macOS-Intel-3.1.15.zip"))

    def test_skips_previews_unsigned_windows_zips_and_unexpected_urls(self):
        foreign = release("v3.1.12", "Clipman-Linux-GUI-3.1.12-linux-x86_64.tar.gz")
        foreign["assets"][0]["browser_download_url"] = "https://example.com/clipman.tar.gz"
        downloads = select_downloads([[
            foreign,
            release("v3.1.13", "Clipman-Linux-GUI-3.1.13-linux-x86_64.tar.gz", draft=True),
            release("v3.1.11", "Clipman-Linux-GUI-3.1.11-linux-x86_64.tar.gz", prerelease=True),
            release("v3.1.10", "Clipman-Linux-GUI-3.1.10-linux-x86_64.tar.gz"),
            release("v3.1.9", "Clipman-Linux-GUI-3.1.9-linux-x86_64.tar.gz"),
            release("v3.1.16", "Clipman-Windows-x64-3.1.16.zip"),
        ]], REPO)
        self.assertEqual(downloads["linux_version"], "3.1.10")
        self.assertNotIn("windows_url", downloads)


if __name__ == "__main__":
    unittest.main()
