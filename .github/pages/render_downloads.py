import json
from pathlib import Path
import re
from string import Template
import sys


CLIENT_TAG = re.compile(r"(mac-)?v([0-9]+\.[0-9]+\.[0-9]+)")
PACKAGE_NAMES = {
    "windows": "Clipman-Windows-x64-{version}.zip",
    "mac_arm": "Clipman-macOS-{version}.zip",
    "mac_intel": "Clipman-macOS-Intel-{version}.zip",
    "linux": "Clipman-Linux-GUI-{version}-linux-x86_64.tar.gz",
    "android": "Clipman-Android-{version}.apk",
}


def select_downloads(pages, repo):
    releases = []
    for page in pages:
        for release in page:
            tag = release["tag_name"]
            match = CLIENT_TAG.fullmatch(tag)
            if match and not release["draft"] and not release["prerelease"]:
                version = match[2]
                releases.append((tuple(map(int, version.split("."))), tag, version, release["assets"]))

    downloads = {}
    for _, tag, version, assets in sorted(releases, key=lambda release: release[0], reverse=True):
        release_url = f"https://github.com/{repo}/releases/download/{tag}/"
        uploaded_names = {
            asset["name"] for asset in assets
            if asset["state"] == "uploaded"
            and asset["browser_download_url"] == release_url + asset["name"]
        }
        for platform, pattern in PACKAGE_NAMES.items():
            if f"{platform}_url" in downloads:
                continue
            if tag.startswith("mac-") and not platform.startswith("mac_"):
                continue
            name = pattern.format(version=version)
            if platform == "linux" and name not in uploaded_names:
                name = name.removesuffix(".tar.gz") + "-manual.tar.gz"
            if name not in uploaded_names or (platform == "windows" and name + ".sig" not in uploaded_names):
                continue
            downloads[f"{platform}_version"] = version
            downloads[f"{platform}_url"] = release_url + name
    return downloads


def main():
    releases, template, output, repo = sys.argv[1:]
    if not re.fullmatch(r"[A-Za-z0-9_.-]+/[A-Za-z0-9_.-]+", repo):
        raise SystemExit("Invalid GitHub repository name.")
    downloads = select_downloads(json.loads(Path(releases).read_text(encoding="utf-8")), repo)
    missing = [platform for platform in PACKAGE_NAMES if f"{platform}_url" not in downloads]
    if missing:
        raise SystemExit("No published packages for: " + ", ".join(missing))
    page = Template(Path(template).read_text(encoding="utf-8")).substitute(downloads)
    Path(output).write_text(page, encoding="utf-8")


if __name__ == "__main__":
    main()
