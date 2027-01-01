# MVP2 world: zones in the game scene

Status: code on `main`; Unity not run for this change (owner: write it on Git, no real Unity test yet).

## What changed
- **`Scripts/World/WorldLayout.cs`** — the town plan as plain data: 7 zones along one main road and two cross roads, and every backend location as a building (door, size, position). Also fast-travel spawn points, the HUD text and NPC slot maths. Engine-independent, so the tests check it.
- **Scene generator** (`Language Quest → Create Home Test Scene`) now builds the whole world from the plan:
  - Home (house + movement test props), School (classroom), City (coffee shop, convenience store, restaurant, open market street), Travel (airport, hotel, tour desk), Office (workspace, meeting room), Career Center (center, interview room), Business District (client office, vendor office).
  - Each building: walls with a doorway toward the road, a sign with the English and Thai name, and a `LocationMarker` trigger.
  - **All 33 NPCs** from `content/en/npcs.json` stand in their own location, facing the door (codes only; names and dialogues still come from the API).
- **M = fast travel**: a menu of the 7 zones (Thai + English); the player is moved to the zone's sign post. Works only when no conversation is open.
- **HUD**: "Here: Coffee Shop · City" (or "Outside · near …").

## Tests
- `WorldLayoutTests` (client): unique codes, no building overlaps a road or another building, every door reaches a road, every spawn is on a road, NPC slots inside the building and clear of the door, HUD and travel texts.
- `WorldLayoutContractTests` (API): the plan covers exactly the backend zones and locations, and every NPC fits in its building.

## To do on the PC (when Unity is used again)
1. Pull `main`, open Unity and let it compile.
2. Run **Language Quest → Create Home Test Scene** once: the committed `Home_Test.unity` is still the old small scene until it is regenerated.
3. Play from Boot: walk the roads or press **M** to travel.

## Limits
- Grey-box primitives only (no art); buildings have no roofs so the camera can see inside.
- Signs use a `TextMesh` with the Thai font; if Thai looks wrong in a sign, the English line is still there.
