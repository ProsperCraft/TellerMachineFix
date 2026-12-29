#!/usr/bin/env bash
# Places shop blocks on a throwaway server without the fix, then restarts it and checks them: without the fix,
# with it, and with it after the broken blocks were saved once more.
# Needs VINTAGE_STORY, SHOP_MODS (unzipped vinconomy/ and commercially/ plus their ZIPs) and a work folder: reload.sh <new work folder>
set -u; W=$1; H=$(cd "$(dirname "$0")/.." && pwd); mkdir "$W" || exit 1
dotnet build "$H/tests/ReloadProbe/ReloadProbe.csproj" -c Release --nologo -v q -o "$W/probe" || exit 1
boot() { timeout 100 nice -n 15 dotnet "$VINTAGE_STORY/VintagestoryServer.dll" --dataPath "$W/$1" > "$W/$1/$2.txt" 2>&1 < /dev/null; echo "exit $?" >> "$W/$1/$2.txt"; }
copy() { cp -r "$W/$1" "$W/$2"; sed -i -E 's/"Port": *[0-9]+/"Port": '$3'/; s#'"$W/$1"'/#'"$W/$2"'/#g; s#'"$W/$1"'"#'"$W/$2"'"#g' "$W/$2/serverconfig.json"; ! grep -q "$W/$1[/\"]" "$W/$2/serverconfig.json" || exit 1; }
fix() { cp "$H"/release/*.zip "$W/$1/Mods/"; }
D=$W/base; mkdir -p "$D/Mods/probe"; cp "$SHOP_MODS"/{vinconomy,commercially}.zip "$D/Mods/"; cp "$W/probe/ReloadProbe.dll" "$H/tests/ReloadProbe/modinfo.json" "$D/Mods/probe/"
timeout 60 dotnet "$VINTAGE_STORY/VintagestoryServer.dll" --dataPath "$D" --genconfig > "$D/config.txt" 2>&1 < /dev/null
python3 -I - "$D/serverconfig.json" <<'P'
import json,sys
c=json.load(open(sys.argv[1],encoding="utf-8-sig")); c.update(Ip="127.0.0.1",Port=44780,AdvertiseServer=False,VerifyPlayerAuth=False,MaxChunkRadius=2)
c["WorldConfig"].update(WorldName="probe",PlayStyle="creativebuilding",PlayStyleLangCode="preset-creativebuilding",WorldType="superflat",AllowCreativeMode=True)
json.dump(c,open(sys.argv[1],"w"))
P
boot base place
copy base plain 44781; copy base fixed 44782; fix fixed; copy base resaved 44783; touch "$W/resaved/placed.txt.resave"
boot plain check & boot fixed check & { boot resaved resave; fix resaved; boot resaved check; } & wait
for v in plain fixed resaved; do echo "== $v"; grep -hE "\[PROBE\]|Teller Machine Fix|initialize a block entity|^exit" "$W/$v"/{resave,check}.txt 2>/dev/null | sed -E 's/^.*\] \[PROBE\]/[PROBE]/' | cut -c1-300; done
