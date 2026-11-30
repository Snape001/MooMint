#!/bin/bash
set -euo pipefail
cd "$(dirname "$0")/.."
build_dir="$PWD/build/macos"
app="$build_dir/MooMint.app"
mkdir -p "$build_dir/ModuleCache" "$app/Contents/MacOS" "$app/Contents/Resources"
swiftc -module-cache-path "$build_dir/ModuleCache" macos/Payroll.swift macos/PayrollTests.swift -o "$build_dir/PayrollTests"
"$build_dir/PayrollTests"
swiftc -O -module-cache-path "$build_dir/ModuleCache" -target arm64-apple-macosx14.0 \
    macos/Payroll.swift macos/MooMintApp.swift -o "$app/Contents/MacOS/MooMint"
cp assets/mint-calf.png "$app/Contents/Resources/mint-calf.png"
iconset="$build_dir/MooMint.iconset"
mkdir -p "$iconset"
for size in 16 32 128 256 512; do
    sips -z "$size" "$size" assets/mint-calf.png --out "$iconset/icon_${size}x${size}.png" >/dev/null
    double=$((size * 2))
    sips -z "$double" "$double" assets/mint-calf.png --out "$iconset/icon_${size}x${size}@2x.png" >/dev/null
done
iconutil -c icns "$iconset" -o "$app/Contents/Resources/MooMint.icns"
cat > "$app/Contents/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
<key>CFBundleName</key><string>MooMint</string>
<key>CFBundleDisplayName</key><string>MooMint</string>
<key>CFBundleIdentifier</key><string>com.snape001.MooMint</string>
<key>CFBundleExecutable</key><string>MooMint</string>
<key>CFBundlePackageType</key><string>APPL</string>
<key>CFBundleShortVersionString</key><string>1.3.4</string>
<key>CFBundleVersion</key><string>5</string>
<key>CFBundleIconFile</key><string>MooMint.icns</string>
<key>LSMinimumSystemVersion</key><string>14.0</string>
<key>LSUIElement</key><true/>
<key>NSHighResolutionCapable</key><true/>
<key>NSPrincipalClass</key><string>NSApplication</string>
</dict></plist>
PLIST
codesign --force --sign - "$app"
version=$(/usr/libexec/PlistBuddy -c 'Print CFBundleShortVersionString' "$app/Contents/Info.plist")
mkdir -p dist
archive="$build_dir/MooMint-$version-macOS-arm64.zip"
ditto -c -k --sequesterRsrc --keepParent "$app" "$archive"
mv "$archive" "dist/MooMint-$version-macOS-arm64.zip"
printf 'Built %s\n' "$app"
