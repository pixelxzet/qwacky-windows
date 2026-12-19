#!/usr/bin/env bash
# Membangun kedua berkas rilis Qwacky untuk Windows dari Linux:
#   rilis/Qwacky-Portabel-x64.exe  satu berkas, tinggal klik
#   rilis/Qwacky-x64.exe           pemasang (menu Start + panel program;
#                                  pilihan hanya-untuk-saya tanpa
#                                  administrator, atau untuk semua
#                                  pengguna dengan izin administrator)
#
# Butuh .NET SDK. Atur DOTNET bila perintahnya bukan "dotnet",
# mis. DOTNET=~/workspace/tools/dotnet/dotnet ./bangun-rilis.sh
set -euo pipefail
cd "$(dirname "$0")"
DOTNET="${DOTNET:-dotnet}"
export DOTNET_CLI_TELEMETRY_OPTOUT=1

echo "== Aplikasi (portabel) =="
"$DOTNET" publish Qwacky.csproj -c Release -r win-x64 --self-contained \
  -p:PublishSingleFile=true -p:PublishTrimmed=true -o publish-win
mkdir -p rilis
cp publish-win/Qwacky.exe Qwacky.exe
cp publish-win/Qwacky.exe rilis/Qwacky-Portabel-x64.exe

echo "== Pemasang =="
# Aplikasi dibungkus terkompresi ke dalam pemasang.
gzip -9 -c publish-win/Qwacky.exe > Pemasang/payload.gz
# Pemasang dipangkas seperti aplikasi: pintasan menu Start
# dibuat lewat IShellLinkW yang dipanggil langsung (tanpa COM
# bawaan .NET, yang tidak cocok dengan pemangkasan dan dulu
# membuat pemasang mati di PC pengguna; pintasan tulisan tangan
# tanpa IShellLinkW terbukti tidak muncul di menu Start).
"$DOTNET" publish Pemasang/Pemasang.csproj -c Release -r win-x64 \
  --self-contained -p:PublishSingleFile=true -p:PublishTrimmed=true \
  -o publish-pasang
cp publish-pasang/Qwacky-x64.exe rilis/Qwacky-x64.exe

# Nama lama tidak dipakai lagi.
rm -f rilis/Qwacky-Pasang.exe rilis/Qwacky-Portabel.exe

echo "== Selesai =="
ls -lh rilis/
