#!/usr/bin/env bash
# Builds the mod, its optional Mod Settings page and the sample mod into out/. Needs only dotnet and the game's DLLs.
# Usage: build.sh <game Managed folder> <folder with 0Harmony.dll> <Mod Settings Scripts folder>
set -euo pipefail
cd "$(dirname "$0")"
name=TimberbornBetterStatistics
flags=(-c Release -v q -nologo "-p:TimberbornManagedDirectory=$1")
rm -rf out .out
dotnet run --project tests/Tests.csproj -v q
dotnet build $name.csproj -o .out/main "${flags[@]}" "-p:TimberbornHarmonyDirectory=$2"
dotnet build optional/$name.ModSettings.csproj -o .out/optional "${flags[@]}" "-p:ModSettingsDirectory=$3" "-p:BetterStatisticsAssembly=$PWD/.out/main/$name.dll"
dotnet build example/BetterStatisticsExample.csproj -o .out/example "${flags[@]}"
mkdir -p out/$name out/BetterStatisticsExample
cp -r mod/. out/$name/
cp .out/main/$name.dll out/$name/
# .bin, so the game never scans it: without Mod Settings its missing references would stop the game.
cp .out/optional/$name.ModSettings.dll out/$name/$name.ModSettings.bin
cp -r example/mod/. out/BetterStatisticsExample/
cp .out/example/BetterStatisticsExample.dll out/BetterStatisticsExample/
