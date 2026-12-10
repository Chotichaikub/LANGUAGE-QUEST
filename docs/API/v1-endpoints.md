# API v1 – endpoints (Phase 2)

Base URL (dev): `https://localhost:7250`. JSON is camelCase. Errors are RFC 7807 `application/problem+json`
(validation errors: `400` with an `errors` object keyed by field name; every problem has a `code` extension).

| Method | Path | Auth | Success | Errors |
|---|---|---|---|---|
| GET | `/api/v1/health/live` | – | 200 | – |
| GET | `/api/v1/health/ready` | – | 200 | 503 |
| POST | `/api/v1/auth/register` | – (rate limited) | **201** `AuthResponse`, `Location: /api/v1/players/me` | 400, 409 `email_taken`, 429 |
| POST | `/api/v1/auth/login` | – (rate limited) | 200 `AuthResponse` | 400, 401 `invalid_credentials`, 429 |
| GET | `/api/v1/players/me` | Bearer | 200 `PlayerProfile` | 401, 404 `player_not_found` |
| GET | `/api/v1/languages` | – | 200 `Language[]` | – |
| GET | `/api/v1/world/zones` | – | 200 `Zone[]` (with `locations`) | – |
| GET | `/api/v1/quests?languageCode=en&zoneCode=CITY&levelCode=A1` | Bearer | 200 `QuestSummary[]` | 400 (bad filter / inactive language), 401 |

Not yet (by design): `POST /quests/{id}/start` and `/complete` → Phase 5 (quest engine, idempotent rewards).

## Shapes

```jsonc
// POST /auth/register
{ "email": "oum@example.com", "password": "Passw0rd!", "displayName": "Oum", "characterName": "Oum" } // characterName optional
// rules: email valid & ≤256; password 8–128 chars with a letter and a digit; names: letters/digits/space/_/- (displayName ≤50, characterName ≤30)

// AuthResponse
{ "accessToken": "eyJ...", "tokenType": "Bearer", "expiresAtUtc": "2026-12-10T07:00:00+00:00",
  "userId": "0193...", "playerId": "0193...", "displayName": "Oum" }

// PlayerProfile
{ "playerId": "...", "userId": "...", "email": "oum@example.com", "displayName": "Oum", "characterName": "Oum",
  "avatarConfig": null, "playerLevel": 1, "totalExp": 0, "coins": 0,
  "languages": [ { "languageCode": "en", "languageName": "English", "currentLevel": "A1", "learningXp": 0 } ] }

// Zone
{ "zoneCode": "CITY", "zoneName": "City", "description": "...", "requiredLevel": 1,
  "locations": [ { "locationCode": "CITY_COFFEE_SHOP", "locationName": "Coffee Shop", "assetKey": "Locations/City/CoffeeShop" } ] }

// QuestSummary — status: Locked | Available | InProgress | Completed | Failed (for the caller)
{ "questId": 5, "questCode": "CITY-001", "title": "Order Coffee", "description": "...", "languageCode": "en",
  "levelCode": "A1", "questType": "Story", "zoneCode": "CITY", "locationCode": "CITY_COFFEE_SHOP",
  "rewardExp": 50, "rewardCoins": 10, "status": "Available" }
```
