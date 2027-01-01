#!/usr/bin/env bash
# Needs VINTAGE_STORY and SHOP_MODS like reload.sh.
cd "$(dirname "$0")/WindowProbe" && dotnet run -c Release
