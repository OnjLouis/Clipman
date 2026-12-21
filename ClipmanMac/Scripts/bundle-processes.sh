#!/bin/zsh
set -euo pipefail

bin="$1"
app="$2"
version="$3"
build="$4"
shift 4

bundle_helper() {
    local name="$1" identifier="$2" executable="$3" product="$4" accessory="$5"
    shift 5
    local bundle="$app/Contents/Helpers/$name.app"
    mkdir -p "$bundle/Contents/MacOS"
    cp "$bin/$product" "$bundle/Contents/MacOS/$executable"
    cat > "$bundle/Contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
  <key>CFBundleExecutable</key>
  <string>$executable</string>
  <key>CFBundleIdentifier</key>
  <string>$identifier</string>
  <key>CFBundleName</key>
  <string>Clipman</string>
  <key>CFBundleDisplayName</key>
  <string>Clipman</string>
  <key>CFBundlePackageType</key>
  <string>APPL</string>
  <key>CFBundleShortVersionString</key>
  <string>$version</string>
  <key>CFBundleVersion</key>
  <string>$build</string>
  <key>LSMinimumSystemVersion</key>
  <string>13.0</string>
  <key>LSUIElement</key>
  <$accessory/>
</dict>
</plist>
PLIST
    codesign --force "$@" "$bundle"
}

bundle_helper "Clipman History" com.andrelouis.clipman.history ClipmanWindow Clipman false "$@"
bundle_helper "Clipman Unlock" com.andrelouis.clipman.unlock ClipmanUnlock ClipmanUnlock true "$@"
