#!/usr/bin/env bash
# Installs Blender 4.5 LTS (free, GPL) to /opt/blender for headless model scripts. Safe to run again.
set -euo pipefail
V=4.5.17
[ -x /opt/blender/blender ] && /opt/blender/blender -b --version 2>/dev/null | grep -q "Blender $V" && { echo "Blender $V ready"; exit 0; }
T=blender-$V-linux-x64.tar.xz
D=$(mktemp -d)
curl -fsSL -o "$D/$T" "https://download.blender.org/release/Blender4.5/$T"
curl -fsSL -o "$D/sums" "https://download.blender.org/release/Blender4.5/blender-$V.sha256"
(cd "$D" && grep " $T\$" sums | sha256sum -c -)
tar -xJf "$D/$T" -C /opt
ln -sfn /opt/blender-$V-linux-x64 /opt/blender
rm -rf "$D"
/opt/blender/blender -b --version | head -1
