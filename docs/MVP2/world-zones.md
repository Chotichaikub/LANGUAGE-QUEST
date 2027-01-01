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

## Update: decoration and Community Services (world expansion)
- **8th zone, Community Services:** clinic (40, 117), bank (53, 117), post office (30, 103) on a third cross road at z = 110 (x −60..60). Fast travel lands at (45, 110).
- **School library** at (−30, 38), next to the classroom.
- **Decoration** (data in `WorldLayout`, built by the scene generator):
  - `ZoneColor` / `RoofColor`: each zone has its own wall colour and a darker roof.
  - Roofs on every closed building; `RoofController` hides the roof of the building the player is in.
  - `Furniture(location)`: two pieces per building, along the side walls in the door half. The door lane and the NPC rows (back half) stay free. Kinds come from `FurnitureKinds` (e.g. clinic = hospital bed + cabinet, bank = ATM + counter).
  - `StreetFurniture()`: lamps and trees every 10 m along each road, and benches along the main road. `Blocks()` keeps them off roads, buildings, doorways, spawn points, sign posts and the movement-test area.
  - Signs moved 0.5 m out from the door so the roof overhang does not cover them.

## Tests
- `WorldLayoutTests` (client): unique codes, no building overlaps a road or another building, every door reaches a road, every spawn is on a road, NPC slots inside the building and clear of the door, HUD and travel texts.
- `WorldLayoutContractTests` (API): the plan covers exactly the backend zones and locations, every NPC fits in its building, and no furniture stands on an NPC.
- Decoration tests (client): furniture inside the walls, off the door lane and off every NPC slot; at least 30 trees and 30 lamps, none blocking anything; every zone has trees nearby; wall colours are unique per zone and roofs darker.

## To do on the PC (when Unity is used again)
1. Pull `main`, open Unity and let it compile.
2. Run **Language Quest → Create Home Test Scene** once: the committed `Home_Test.unity` is still the old small scene until it is regenerated.
3. Play from Boot: walk the roads or press **M** to travel.

## Limits
- Grey-box primitives only (no art). Roofs hide only for the building the player stands in.
- Signs use a `TextMesh` with the Thai font; if Thai looks wrong in a sign, the English line is still there.
