#!/usr/bin/env bash
# Clicks on stalls on two throwaway servers, without the fix and with it. Needs VINTAGE_STORY and SHOP_MODS like reload.sh: clicks.sh <new work folder>
set -u; W=$1; H=$(cd "$(dirname "$0")/.." && pwd); mkdir "$W" || exit 1
dotnet build "$H/tests/ClickProbe/ClickProbe.csproj" -c Release --nologo -v q -o "$W/probe" || exit 1
run() { local D=$W/$1; mkdir -p "$D/Mods/probe"; cp "$SHOP_MODS"/{vinconomy,commercially}.zip "$D/Mods/"; cp "$W/probe/ClickProbe.dll" "$H/tests/ClickProbe/modinfo.json" "$D/Mods/probe/"
[ "$1" = plain ] || cp "$H"/release/tellermachinefix_1.0.2.zip "$D/Mods/"
timeout 60 dotnet "$VINTAGE_STORY/VintagestoryServer.dll" --dataPath "$D" --genconfig > "$D/config.txt" 2>&1 < /dev/null
python3 -I - "$D/serverconfig.json" $2 <<'P'
import json,sys
c=json.load(open(sys.argv[1],encoding="utf-8-sig")); c.update(Ip="127.0.0.1",Port=int(sys.argv[2]),AdvertiseServer=False,VerifyPlayerAuth=False,MaxChunkRadius=2)
c["WorldConfig"].update(WorldName="probe",PlayStyle="creativebuilding",PlayStyleLangCode="preset-creativebuilding",WorldType="superflat",AllowCreativeMode=True)
json.dump(c,open(sys.argv[1],"w"))
P
timeout 65 nice -n 15 dotnet "$VINTAGE_STORY/VintagestoryServer.dll" --dataPath "$D" > "$D/run.txt" 2>&1 < /dev/null; echo "exit $?" >> "$D/run.txt"; }
run plain 44795 & run fixed 44796 & wait
for v in plain fixed; do echo "== $v"; grep -hE "\[PROBE\]|Teller Machine Fix\]|\[(Error|Fatal)\]|^exit" "$W/$v/run.txt" | sed -E 's/^.*\[PROBE\]/[PROBE]/' | cut -c1-240; done
