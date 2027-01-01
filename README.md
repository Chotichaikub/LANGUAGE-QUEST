# LANGUAGE QUEST — Phase 1–6: Foundation, Core backend, Unity core, NPC & Dialogue, Quest engine, Learning engine

เกม 3D Life-Sim + RPG สำหรับเรียนภาษา (ดูขอบเขตเต็มใน *Language Quest Development Handoff v1.0*)
Repository นี้อยู่ที่ **Phase 2**: Phase 1 (โครง repo, .NET solution แบบ layered, EF Core + SQL Server, Health endpoint, Unity เรียก API ผ่าน HTTPS) + Phase 2 (Core tables, seed data, Auth และ API ผู้เล่น/ภาษา/โลก/เควสต์ — ดูข้อ 6) + Phase 3 (Input, Player controller, Camera, ฉากทดสอบ Home_Test — ดูข้อ 7) + Phase 4 (NPC, การโต้ตอบ, หน้าต่างบทสนทนา, บทสนทนาแบบ guided จาก API — ดูข้อ 8) + Phase 5 (Quest engine: เข้าสู่ระบบ, ทำเควสต์ Order Coffee ครบทุกขั้น, EXP/Coins แบบไม่ซ้ำ — ดูข้อ 9) + Phase 6 (Learning engine: คลังคำศัพท์, ทบทวนแบบ spaced repetition, ทักษะ 5 ด้าน, คำแนะนำ — ดูข้อ 10)

```
LANGUAGE-QUEST/
├── client/LanguageQuest.Unity/Assets/   ← Unity scripts (API client, Boot, Editor menu, EditMode tests)
├── server/LanguageQuest.sln
│   ├── LanguageQuest.Api/               ← ASP.NET Core host, /api/v1/health/*
│   ├── LanguageQuest.Application/       ← abstractions (IDatabaseConnectivity)
│   ├── LanguageQuest.Domain/            ← (entities เริ่ม Phase 2)
│   ├── LanguageQuest.Infrastructure/    ← EF Core DbContext, Migrations, DI
│   └── tests/                           ← Api.Tests, Infrastructure.Tests, Client.Tests
├── database/  docs/  assets-source/  scripts/
└── .github/workflows/server-ci.yml      ← build + test + SQL Server 2022 ใน CI
```

---

## 0. เครื่องมือที่ต้องมี (Windows)

| เครื่องมือ | ตรวจสอบ | หมายเหตุ |
|---|---|---|
| .NET SDK 10.0.1xx ขึ้นไป | `dotnet --version` | |
| SQL Server LocalDB (มากับ Visual Studio “Data storage” workload หรือ SQL Server Express) | `sqllocaldb info` | ใช้ SQL Server ตัวอื่นได้ — ดูข้อ 2.3 |
| Git | `git --version` | |
| Unity Hub + **Unity 6 LTS** (เวอร์ชันล่าสุดใน Hub) + module *Android Build Support* | | Android ใช้จริงใน Phase 8 |
| IDE: Visual Studio 2022/2026, Rider หรือ VS Code + C# Dev Kit | | |

---

## 1. Git

```powershell
cd LANGUAGE-QUEST
git log --oneline          # ถ้าแตกจาก zip จะมี commit แรกอยู่แล้ว
# หรือถ้าเริ่มใหม่:  git init -b main; git add .; git commit -m "Phase 1 foundation"
git remote add origin <URL ของ repo คุณ>
git push -u origin main    # GitHub Actions 'server-ci' จะรันให้อัตโนมัติ
```

---

## 2. Backend (.NET)

### 2.1 Build + Test (ไม่ต้องมี SQL Server)

```powershell
cd server
dotnet tool restore                 # ติดตั้ง dotnet-ef ตามเวอร์ชันใน .config/dotnet-tools.json
dotnet restore LanguageQuest.sln
dotnet build LanguageQuest.sln -c Release --no-restore
dotnet test  LanguageQuest.sln -c Release --no-build
```

**ผลที่ต้องได้:** build สำเร็จ, test ผ่านทั้งหมด **ยกเว้น 2 tests ที่ถูก Skip** (`SqlServerMigrationTests` — จะรันเมื่อมี SQL Server, ข้อ 2.3)

หรือรันสคริปต์เดียวจบ: `./scripts/verify-phase1.ps1`

### 2.2 ตรวจว่า Migration ตรงกับ Model

```powershell
dotnet ef migrations has-pending-model-changes --project LanguageQuest.Infrastructure --startup-project LanguageQuest.Api
```
ผลที่ต้องได้: `No changes have been made to the model since the last migration.`

### 2.3 สร้างฐานข้อมูลด้วย Migration

**LocalDB (ค่า default ของ Development):**
```powershell
dotnet ef database update --project LanguageQuest.Infrastructure --startup-project LanguageQuest.Api
```
ผลที่ต้องได้: สร้าง DB `LanguageQuest_Dev`, ตาราง `__EFMigrationsHistory` มี 2 แถว (`..._InitialCreate`, `..._AddCoreTables`) และมีตาราง Core + seed data (ดูข้อ 6.1)

**SQL Server ตัวอื่น / Docker:** อย่าแก้ appsettings — ใช้ User Secrets (ไม่เข้า git):
```powershell
cd LanguageQuest.Api
dotnet user-secrets set "ConnectionStrings:LanguageQuest" "Server=localhost,1433;Database=LanguageQuest_Dev;User ID=sa;Password=<รหัสของคุณ>;TrustServerCertificate=True"
```
(หรือ environment variable `ConnectionStrings__LanguageQuest`)

**รัน test กับ SQL Server จริง** (สร้าง DB ชั่วคราว → migrate → ลบทิ้ง):
```powershell
$env:LQ_TEST_SQLSERVER = "Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True"
dotnet test LanguageQuest.sln -c Release
# หรือ: ./scripts/verify-phase1.ps1 -WithDatabase
```
ผลที่ต้องได้: ผ่านทั้งหมด, **Skip = 0**

### 2.4 รัน API และเรียก Health endpoint

```powershell
dotnet dev-certs https --trust            # ครั้งแรกครั้งเดียว (ยืนยัน dialog)
dotnet run --project LanguageQuest.Api --launch-profile https
```
API ฟังที่ `https://localhost:7250` และ `http://localhost:5250`

```powershell
curl.exe -i https://localhost:7250/api/v1/health/live
curl.exe -i https://localhost:7250/api/v1/health/ready
```

| สถานการณ์ | `/health/live` | `/health/ready` |
|---|---|---|
| ปกติ (DB สร้างแล้วตามข้อ 2.3) | 200 `"status":"Healthy"` | 200 `"Healthy"`, check `database` = `Database is reachable.` |
| ยังไม่สร้าง DB / LocalDB ไม่ทำงาน | 200 | **503** `"Unhealthy"`, `Database is unreachable.` |
| SQL Server ค้าง | 200 | **503** หลัง ~5 วินาที, `A timeout occurred while running check.` |
| ไม่ได้ตั้ง connection string (Production) | API ไม่ start — log `OptionsValidationException: Connection string 'ConnectionStrings:LanguageQuest' is missing.` | |

ตัวอย่าง response จริง:
```json
{"status":"Healthy","totalDurationMs":11.75,"checkedAtUtc":"2026-12-09T11:53:46.57+00:00",
 "checks":[{"name":"database","status":"Healthy","durationMs":4.34,"description":"Database is reachable."}]}
```
ใน Visual Studio / Rider ใช้ไฟล์ `server/LanguageQuest.Api/LanguageQuest.Api.http` ได้เลย

---

## 3. Unity client

> ตั้งแต่ Phase 3 โปรเจกต์ Unity ทั้งหมด (`Assets/`, `Packages/`, `ProjectSettings/`) อยู่ใน repo แล้ว (Unity **6.7 LTS, 6000.7.0f1**):
> เครื่องใหม่แค่ Unity Hub → **Add → Add project from disk** → เลือก `client\LanguageQuest.Unity` แล้วข้ามไปข้อ 3.3
> ขั้นตอน 3.1–3.2 ด้านล่างเก็บไว้เป็นประวัติการตั้งค่าครั้งแรก

### 3.1 สร้าง Unity project (ครั้งแรกครั้งเดียว — ทำแล้วใน Phase 1)
1. เปลี่ยนชื่อโฟลเดอร์ `client\LanguageQuest.Unity` → `client\_unity_src` ชั่วคราว
2. Unity Hub → **New project** → Editor **Unity 6 LTS** → Template **Universal 3D** →
   Project name `LanguageQuest.Unity`, Location `<repo>\client` → **Create project**
3. ปิด Unity, คัดลอก *ทุกอย่างใน* `client\_unity_src\Assets\` ไปรวมใน `client\LanguageQuest.Unity\Assets\` แล้วลบ `client\_unity_src`
4. เปิดโปรเจกต์ใน Hub อีกครั้ง → รอ compile เสร็จ, **Console ต้องไม่มี error สีแดง**
5. ตรวจ *Edit → Project Settings → Editor*: Version Control = **Visible Meta Files**, Asset Serialization = **Force Text** (ค่า default ของ Unity 6)

### 3.2 สร้าง Boot scene
เมนู **Language Quest → Create Boot Scene**
→ ได้ `Assets/Scenes/Boot.unity` + `Assets/ScriptableObjects/Config/ApiClientSettings.asset` และ Boot อยู่ลำดับแรกใน Build Settings

### 3.3 ทดสอบ Unity → API
1. รัน API ตามข้อ 2.4 (profile `https`)
2. เปิด `Boot.unity` → กด **Play**
3. **ผลที่ต้องได้** (มุมซ้ายบนของ Game view และใน Console):
   - `health/live : OK 200 - Healthy`
   - `health/ready: OK 200 - Healthy` (หรือ `FAILED 503` ถ้ายังไม่ได้ทำข้อ 2.3 — แสดงว่าเชื่อม API ได้แล้ว แต่ DB ยังไม่พร้อม)
4. หยุด API แล้วกด **Retry** → ต้องเห็น `FAILED 0 - ...` (เกมไม่ค้าง/ไม่ crash)

**ถ้าขึ้น SSL/certificate error** (เช่น `Unable to complete SSL connection`): Editor ยังไม่เชื่อ dev certificate
ทางเลือกสำรองสำหรับ Editor เท่านั้น: เลือก `ApiClientSettings.asset` → Base Url = `http://localhost:5250` และติ๊ก **Allow Insecure Loopback In Editor**
(ระบบจะยอมให้ http เฉพาะ localhost/127.0.0.1 และเฉพาะใน Editor — build จริงยังบังคับ HTTPS เสมอ)

### 3.4 Unity tests
*Window → General → Test Runner → EditMode → Run All* → ต้องผ่าน 2 tests (`ApiUrlBuilderEditModeTests`)

### 3.5 Commit ไฟล์ที่ Unity สร้าง
```powershell
git add client/LanguageQuest.Unity
git commit -m "Unity project settings and Boot scene"
```
(`.gitignore` กัน Library/Temp/Logs/UserSettings ไว้แล้ว — ต้อง commit `.meta`, `ProjectSettings/`, `Packages/`)

---

## 4. Phase 1 Acceptance Checklist

| # | เกณฑ์ (Handoff §13 Day 1–5) | วิธีตรวจ | ผ่าน? |
|---|---|---|---|
| 1 | มี Git repository + commit แรก | `git log` | ☐ |
| 2 | `dotnet build` สำเร็จ | ข้อ 2.1 | ☐ |
| 3 | `dotnet test` ผ่าน (Skip 2 ได้เมื่อไม่มี SQL) | ข้อ 2.1 | ☐ |
| 4 | Migration snapshot ตรงกับ model | ข้อ 2.2 | ☐ |
| 5 | สร้าง DB ด้วย migration ได้ | ข้อ 2.3 + SQL test Skip = 0 | ☐ |
| 6 | API รันได้, health endpoint ตอบ | ข้อ 2.4 | ☐ |
| 7 | Unity project เปิดได้, Boot scene กด Play ได้ ไม่มี error | ข้อ 3.1–3.2 | ☐ |
| 8 | Unity เรียก API สำเร็จ | ข้อ 3.3 | ☐ |
| 9 | Unity EditMode tests ผ่าน | ข้อ 3.4 | ☐ |
| 10 | CI `server-ci` เขียว (ถ้า push ขึ้น GitHub) | แท็บ Actions | ☐ |

**เงื่อนไขเข้า Phase 2:** ข้อ 1–9 ผ่านทั้งหมด → ส่งผล (output ของ `dotnet test` + screenshot Boot scene) กลับมา

---

## 5. Security notes (Phase 1)
- ไม่มี secret ใน repo: connection string ของ dev = LocalDB (Windows auth); อย่างอื่นใช้ User Secrets / env var
- Unity ไม่มี key ใดๆ และไม่เชื่อม SQL Server โดยตรง — คุยกับ backend ผ่าน REST เท่านั้น
- Health response ไม่เปิดเผย exception/connection detail (log ฝั่ง server เท่านั้น)
- รหัสผ่านใน `.github/workflows/server-ci.yml` ใช้กับ container ชั่วคราวใน CI เท่านั้น

---

## 6. Phase 2 — Core backend

### 6.1 อัปเดตฐานข้อมูล
```powershell
cd server
git pull
dotnet ef database update --project LanguageQuest.Infrastructure --startup-project LanguageQuest.Api
```
ผลที่ต้องได้: migration `AddCoreTables` ถูก apply และใน DB มี

| ตาราง | แถว seed |
|---|---|
| `Languages` | 3 (en ใช้งาน, ja/ko ยังปิด) |
| `Zones` | 4 (HOME, SCHOOL, CITY, OFFICE — Office ต้อง Level 3) |
| `Locations` | 7 (เช่น `CITY_COFFEE_SHOP`) |
| `Quests` | 10 (HOME-001 … OFFICE-003) |
| `QuestSteps` | 4 (ของ CITY-001 Order Coffee) |
| `Users`, `Players`, `PlayerLanguages`, `PlayerQuests` | 0 (สร้างตอนสมัคร/เล่น) |

ตรวจเร็ว ๆ: `sqlcmd -S "(localdb)\MSSQLLocalDB" -d LanguageQuest_Dev -Q "SELECT QuestCode, LevelCode, RewardExp FROM Quests ORDER BY SortOrder"`

### 6.2 JWT signing key
- **Development:** ไม่ต้องตั้งอะไร — API สุ่ม key ให้ทุกครั้งที่ start (token เก่าใช้ไม่ได้หลัง restart → login ใหม่)
- **เครื่องอื่น/Production:** ต้องตั้ง ไม่งั้น API ไม่ start (`Jwt:SigningKey ... is missing`):
```powershell
cd LanguageQuest.Api
dotnet user-secrets set "Jwt:SigningKey" "<สุ่มอย่างน้อย 32 ตัวอักษร>"
```

### 6.3 ลองเรียก API
รัน API (ข้อ 2.4) แล้วเปิด `server/LanguageQuest.Api/LanguageQuest.Api.http` กดรันทีละ request ตามลำดับ: **Register → Login → players/me → languages → world/zones → quests**

| Request | ผลที่ต้องได้ |
|---|---|
| Register | **201** มี `accessToken` (ครั้งที่ 2 ด้วย email เดิม → **409**) |
| Login | **200** มี `accessToken`; รหัสผิด → **401** `Invalid email or password.` |
| players/me (ไม่มี token) | **401** |
| players/me | **200** `playerLevel 1`, `totalExp 0`, `coins 0`, languages = `en / A1` |
| languages | 3 ภาษา, `en` เป็น `isActive: true` |
| world/zones | 4 zones เรียง HOME, SCHOOL, CITY, OFFICE |
| quests?zoneCode=CITY | 3 เควสต์ (CITY-001..003) `status: Available`; ไม่ใส่ filter = 10 เควสต์ และ OFFICE-* เป็น `Locked` |

รายละเอียด endpoint ทั้งหมด: `docs/API/v1-endpoints.md`

### 6.4 Phase 2 Acceptance Checklist

| # | เกณฑ์ | วิธีตรวจ | ผ่าน? |
|---|---|---|---|
| 1 | `dotnet build` + `dotnet test` ผ่าน (Skip 2 ได้เมื่อไม่มี SQL) | ข้อ 2.1 | ☐ |
| 2 | Migration snapshot ตรงกับ model | ข้อ 2.2 | ☐ |
| 3 | `database update` สร้างตาราง + seed ครบตามข้อ 6.1 | ข้อ 6.1 | ☐ |
| 4 | SQL Server tests ผ่าน (Skip = 0) | ข้อ 2.3 `-WithDatabase` | ☐ |
| 5 | Register / Login / players/me ทำงานตามตาราง 6.3 | ข้อ 6.3 | ☐ |
| 6 | languages / world/zones / quests ทำงานตามตาราง 6.3 | ข้อ 6.3 | ☐ |
| 7 | CI `server-ci` เขียว | แท็บ Actions / PR | ☐ |

**เงื่อนไขเข้า Phase 3 (Unity core):** Phase 1 ข้อ 6–9 และ Phase 2 ข้อ 1–7 ผ่าน

ดูเหตุผลการตัดสินใจทางเทคนิคที่ `docs/Architecture/phase-1-decisions.md`, `docs/Architecture/phase-2-decisions.md` และสถานะงานที่ `CHANGELOG.md`

---

## 7. Phase 3 — Unity core (Input, Player, Camera, ฉากทดสอบ)

### 7.1 เปิดโปรเจกต์และสร้างฉาก
1. `git pull` แล้วเปิด `client\LanguageQuest.Unity` ใน Unity Hub → รอ compile, **Console ไม่มี error สีแดง**
2. เมนู **Language Quest → Create Home Test Scene** → ได้ `Assets/Scenes/Home_Test.unity` + วัสดุใน `Assets/Art/Materials/Placeholder/`
3. *File → Build Profiles* (หรือ Build Settings): ลำดับฉากต้องเป็น **0 Boot, 1 Home_Test**
4. ถ้า Boot scene ยังไม่มี/เสีย: เมนู **Language Quest → Create Boot Scene** แล้วทำข้อ 2 ซ้ำ

### 7.2 ทดสอบในฉาก Home_Test (เปิด `Home_Test.unity` → Play)
| ทดสอบ | ผลที่ต้องได้ |
|---|---|
| คลิกใน Game view | เมาส์ถูกจับ (ซ่อน) — ขยับเมาส์แล้วกล้องหมุนรอบตัวละคร; **Esc** ปล่อยเมาส์ |
| W/A/S/D หรือลูกศร | แคปซูลสีน้ำเงินเดินตามทิศ **ที่กล้องหันอยู่** และหันหน้าไปทางที่เดิน (กล่องสีส้มคือด้านหน้า) |
| กด Shift ค้าง | วิ่ง — HUD มุมซ้ายบน Speed ≈ **6.5** (เดิน ≈ **3.5**) |
| เดินออกประตูทิศเหนือ → ตามทางเดินหิน | ถึงอาคาร Coffee Shop (กล่องน้ำตาล ป้ายส้ม) |
| ทางลาดด้านตะวันออก (x ≈ 12) | เดินขึ้นได้ถึงแท่นบน, ลงได้ ไม่ลื่นไถล |
| บันได 8 ขั้นด้านตะวันตก (x ≈ −12) | เดินขึ้น/ลงได้เอง ไม่ต้องกระโดด |
| เดินชิดกำแพงบ้าน / เสา แล้วหมุนกล้องไปด้านหลัง | กล้องเลื่อนเข้ามาหน้ากำแพง **ไม่มองทะลุ** |
| เดินตกขอบพื้น | กลับมาเกิดที่จุดเริ่มในบ้าน |
| (มี gamepad) Left stick / Right stick / L3 | เดิน / หมุนกล้อง / วิ่ง |

### 7.3 ทดสอบ Boot → Home_Test
1. รัน API (ข้อ 2.4) → เปิด `Boot.unity` → Play → health ทั้งสองเป็น OK 200 → **โหลด Home_Test เอง** ภายใน ~1 วินาที
2. หยุด API → Play ใหม่ → ขึ้น `Backend not ready...` → กด **Continue offline** → เข้า Home_Test ได้

### 7.4 Unity tests
*Window → General → Test Runner*
- **EditMode → Run All**: ผ่านทั้งหมด (6 tests)
- **PlayMode → Run All**: ผ่านทั้งหมด (7 tests: เดิน, ตกถึงพื้น, วิ่ง, เดินตามทิศกล้อง, respawn, กล้องชนกำแพง, จำกัดมุมก้มเงย)

.NET (CI): `dotnet test` ใน `server/` รวม test ของ `MovementMath`, `CameraMath`, `BootDecision` แล้ว

### 7.5 Phase 3 Acceptance Checklist
| # | เกณฑ์ | วิธีตรวจ | ผ่าน? |
|---|---|---|---|
| 1 | Unity project อยู่ใน repo, เปิดได้ไม่มี error สีแดง, ไม่มีไฟล์ตัวอย่างของ template | ข้อ 7.1 | ☐ |
| 2 | สร้าง Home_Test ด้วยเมนูได้, Build order = Boot, Home_Test | ข้อ 7.1 | ☐ |
| 3 | เดิน/วิ่ง/หันตัวตามทิศกล้อง ด้วย keyboard + mouse | ข้อ 7.2 | ☐ |
| 4 | ขึ้นทางลาดและบันไดได้, ตกขอบแล้ว respawn | ข้อ 7.2 | ☐ |
| 5 | กล้องหมุนด้วยเมาส์, จำกัดมุม, ไม่มองทะลุกำแพง | ข้อ 7.2 | ☐ |
| 6 | Boot → Home_Test อัตโนมัติ (online) และ Continue offline ได้ | ข้อ 7.3 | ☐ |
| 7 | Unity EditMode + PlayMode tests ผ่าน | ข้อ 7.4 | ☐ |
| 8 | CI `server-ci` เขียว | PR | ☐ |

**เงื่อนไขเข้า Phase 4 (NPC & Dialogue):** ข้อ 1–8 ผ่าน

ดูเหตุผลการตัดสินใจที่ `docs/Architecture/phase-3-decisions.md`

---

## 8. Phase 4 — NPC & Dialogue

### 8.1 Backend
```powershell
cd server
git pull
dotnet ef database update --project LanguageQuest.Infrastructure --startup-project LanguageQuest.Api
dotnet test LanguageQuest.sln -c Release
```
ผลที่ต้องได้: migration `AddNpcsAndDialogues` ถูก apply (ตาราง `Npcs` 2 แถว, `Dialogues` 2 แถว), test ผ่านทั้งหมด (Skip 2 ได้เมื่อไม่ตั้ง `LQ_TEST_SQLSERVER`)

รัน API (ข้อ 2.4) แล้วลองใน `LanguageQuest.Api.http` หรือเบราว์เซอร์:
| Request | ผลที่ต้องได้ |
|---|---|
| `GET /api/v1/npcs` | 2 NPC: `FRIEND_SAM` (Sam), `BARISTA` (Mia) พร้อม `defaultDialogueCode` |
| `GET /api/v1/npcs?locationCode=CITY_COFFEE_SHOP` | เฉพาะ Mia |
| `GET /api/v1/npcs?locationCode=MOON_BASE` | **404** `location_not_found` |
| `GET /api/v1/dialogues/DLG-CITY-001-ORDER` | 200, `startNodeId: "greet"`, 5 nodes, ทุก node มี `translationTh` |
| `GET /api/v1/dialogues/DLG-NOPE` | **404** `dialogue_not_found` |

### 8.2 Unity — สร้างฉากใหม่
1. `git pull` → เปิด Unity → รอ compile, **Console ไม่มี error สีแดง**
2. เมนู **Language Quest → Create Home Test Scene** (สร้างทับของเดิม) → ฉากมี `NPC_FRIEND_SAM`, `NPC_BARISTA`, `Dialogue` และไฟล์ใหม่ `Assets/UI/LanguageQuestPanelSettings.asset`, `Assets/UI/LanguageQuestTheme.tss`

### 8.3 ทดสอบในเกม (รัน API ไว้, เปิด Home_Test → Play)
| ทดสอบ | ผลที่ต้องได้ |
|---|---|
| เดินไปหาแคปซูลสีเขียว (Sam) ในบ้าน หันหน้าเข้าหา ระยะ ~2 ม. | ด้านล่างจอขึ้น **`[E] คุยกับ Sam`**; หันหลังหรือเดินออกห่าง → ข้อความหาย |
| กด **E** | กล่องบทสนทนาขึ้น: ชื่อ Sam, ประโยคภาษาอังกฤษ + **คำแปลไทยอ่านออก**, ตัวเลือก 3 ข้อ; ตัวละครหยุดเดิน, เมาส์ปรากฏ |
| เลือกข้อที่ผิด (เช่น "I am fine, thank you.") ด้วยการคลิกหรือกดเลข | กรอบ feedback สีแดง "ลองอีกครั้งนะ" + คำอธิบายไทย → กด Space/ลองใหม่ → กลับมาคำถามเดิม |
| เลือกข้อที่ดีที่สุด | feedback สีเขียว "ยอดเยี่ยม!" → ต่อไป → จบด้วย "Welcome to the neighborhood!" → **จบบทสนทนา** → เดินต่อได้, เมาส์ถูกจับอีกครั้ง |
| T / H | ซ่อน-แสดงคำแปล / คำใบ้ |
| Esc ระหว่างคุย | ปิดกล่องทันที เดินต่อได้ |
| เดินไปร้านกาแฟ คุยกับ Mia (แคปซูลชมพูหลังเคาน์เตอร์) | บทสนทนา Order Coffee ครบ 5 ช่วง: สั่ง → ขนาด → ทานที่นี่/กลับบ้าน → จ่ายเงิน → ขอบคุณ |
| หยุด API แล้ว Play ใหม่ → คุยกับ NPC | ขึ้น "Sorry, I can't talk right now." + คำอธิบายไทย, กดปิดได้, เกมไม่ค้าง |

> ถ้าสระ/วรรณยุกต์ไทยลอยหรือซ้อนกัน: *Edit → Project Settings → UI Toolkit* → เปลี่ยน **Text Generator** (หรือ *Enable Advanced Text*) เป็น **Advanced** แล้ว Play ใหม่

### 8.4 Unity tests
- **EditMode → Run All**: ผ่านทั้งหมด (9 tests)
- **PlayMode → Run All**: ผ่านทั้งหมด (10 tests)

### 8.5 Phase 4 Acceptance Checklist
| # | เกณฑ์ | วิธีตรวจ | ผ่าน? |
|---|---|---|---|
| 1 | Migration + seed NPC/Dialogue, test .NET ผ่าน | ข้อ 8.1 | ☐ |
| 2 | API npcs / dialogues ตอบตามตาราง | ข้อ 8.1 | ☐ |
| 3 | เดินเข้าใกล้ + หันหา NPC แล้วขึ้น prompt, กด E เริ่มคุย | ข้อ 8.3 | ☐ |
| 4 | กล่องบทสนทนาแสดงภาษาอังกฤษ + ไทยถูกต้อง, เลือกตอบด้วยเมาส์/คีย์บอร์ดได้, feedback ถูกสี | ข้อ 8.3 | ☐ |
| 5 | Order Coffee กับ Mia เล่นจนจบได้, ตอบผิดได้ลองใหม่ | ข้อ 8.3 | ☐ |
| 6 | API ปิด → NPC พูด fallback, เกมไม่ค้าง | ข้อ 8.3 | ☐ |
| 7 | Unity EditMode + PlayMode tests ผ่าน | ข้อ 8.4 | ☐ |
| 8 | CI `server-ci` เขียว | PR | ☐ |

**เงื่อนไขเข้า Phase 5 (Quest engine):** ข้อ 1–8 ผ่าน

ดูเหตุผลการตัดสินใจที่ `docs/Architecture/phase-4-decisions.md`

---

## 9. Phase 5 — Quest engine

### 9.1 รอบที่ 1: Backend
```powershell
cd server
git pull
dotnet ef database update --project LanguageQuest.Infrastructure --startup-project LanguageQuest.Api
dotnet run --project LanguageQuest.Api --launch-profile https
```
migration `AddQuestProgressAndRewards` ต้องถูก apply แล้วใช้ `LanguageQuest.Api.http`: Register (email ใหม่) → Login → ส่วน **Phase 5** ทีละ request
| Request | ผลที่ต้องได้ |
|---|---|
| Quest detail | 200, 4 steps, ใน JSON **ไม่มี** `correctOptionId` / `expectedPhrases` / `sampleAnswer` |
| Start | `InProgress`, `currentStepOrder: 1` |
| Step 1, 2 | `passed: true` |
| Step 3 WRONG / right | `passed: false` + `mistakeCount: 1` + `feedbackTh` / `passed: true` |
| Step 4 | `passed: true`, `canComplete: true`, มี `sampleAnswer` |
| Complete ×2 | ครั้งแรก `score: 90`, +50 EXP +10 Coins; ครั้งที่สอง `alreadyCompleted: true`, `totalExp` ยัง 50 |
| Locked quest | **409** `quest_locked` |

### 9.2 รอบที่ 2: Unity
1. `git pull` → เปิด Unity → Console ไม่มี error สีแดง
2. เมนู **Language Quest → Create Boot Scene** แล้ว **Language Quest → Create Home Test Scene** (สร้างทับทั้งสองฉาก)
3. รัน API → เปิด `Boot.unity` → Play

| ทดสอบ | ผลที่ต้องได้ |
|---|---|
| Boot | health OK แล้วขึ้นหน้า **เข้าสู่ระบบ** (ไทยอ่านออก) |
| ใส่รหัสผิด | ข้อความแดง "อีเมลหรือรหัสผ่านไม่ถูกต้อง" |
| สมัครสมาชิก (email ใหม่) | เข้า Home_Test อัตโนมัติ, มุมขวาบน `ชื่อ   Lv 1   EXP 0/100   Coins 0` |
| คุยกับ Mia | หน้า "เควสต์ใหม่: Order Coffee" + รางวัล → เลือก **รับเควสต์** |
| ขั้นที่ 1 | บทสนทนา Order Coffee เดิม → จบแล้วไปขั้นต่อไปเอง |
| ขั้นที่ 2 | รายการคำศัพท์ 5 คำ + ความหมายไทย → "จำแล้ว ไปต่อ" |
| ขั้นที่ 3 | คำถามเลือกตอบ: ผิด → feedback แดง + คำใบ้ → ลองใหม่; ถูก → เขียว |
| ขั้นที่ 4 | ช่องพิมพ์: พิมพ์ `A large coffee to go` → "ยังขาดคำว่า: please"; พิมพ์ `Can I have a large coffee to go, please?` → ผ่าน + Model answer |
| ผลลัพธ์ | "เควสต์สำเร็จ!" คะแนน (100 − 10 ต่อข้อผิด) +50 EXP +10 Coins; HUD อัปเดตเป็น EXP 50/100 Coins 10 |
| คุยกับ Mia อีกครั้ง | ไม่เสนอเควสต์แล้ว คุยเล่นได้ตามปกติ |
| ปิดกล่อง (Esc) กลางเควสต์ แล้วคุยใหม่ | "เควสต์ค้างอยู่" → ทำต่อจากขั้นเดิม |
| หยุด API ระหว่างเควสต์แล้วส่งคำตอบ | หน้า "ส่งคำตอบไม่สำเร็จ" + ลองอีกครั้ง/ปิด (เปิด API แล้วกดลองอีกครั้งได้) |
| เปิด Home_Test ตรง ๆ (ไม่ผ่าน Boot) | HUD บอกว่ายังไม่ได้เข้าสู่ระบบ, คุยกับ Mia ได้แบบไม่มีเควสต์ |

### 9.3 Unity tests
EditMode → Run All: **12** ผ่าน · PlayMode → Run All: **10** ผ่าน

### 9.4 Phase 5 Acceptance Checklist
| # | เกณฑ์ | วิธีตรวจ | ผ่าน? |
|---|---|---|---|
| 1 | Migration + test .NET ผ่าน, CI เขียว (รวม test ยิง complete พร้อมกันบน SQL Server) | ข้อ 9.1 / PR | ☐ |
| 2 | API ไม่ส่งเฉลย, ตรวจคำตอบฝั่ง server, ทำขั้นตอนตามลำดับ | ข้อ 9.1 | ☐ |
| 3 | Complete ซ้ำไม่ได้รางวัลซ้ำ | ข้อ 9.1 | ☐ |
| 4 | Unity: สมัคร/เข้าสู่ระบบได้, ข้อความผิดพลาดเป็นไทย | ข้อ 9.2 | ☐ |
| 5 | Unity: รับและทำ Order Coffee ครบ 4 ขั้นจนได้ EXP/Coins, HUD อัปเดต | ข้อ 9.2 | ☐ |
| 6 | ทำต่อจากขั้นเดิมได้หลังปิดกล่อง, เน็ตหลุดแล้วลองใหม่ได้ | ข้อ 9.2 | ☐ |
| 7 | Unity EditMode + PlayMode tests ผ่าน | ข้อ 9.3 | ☐ |

**เงื่อนไขเข้า Phase 6 (Learning engine):** ข้อ 1–7 ผ่าน

ดูเหตุผลการตัดสินใจที่ `docs/Architecture/phase-5-decisions.md`

---

## 10. Phase 6 — Learning engine

### 10.1 รอบที่ 1: Backend
```powershell
cd server
git pull
dotnet ef database update --project LanguageQuest.Infrastructure --startup-project LanguageQuest.Api
dotnet run --project LanguageQuest.Api --launch-profile https
```
migration `AddLearningEngine` ต้องถูก apply แล้วใช้ `LanguageQuest.Api.http`: Register (**email ใหม่**) → Login → เล่น Phase 5 ครบ (ตอบ Step 3 ผิด 1 ครั้ง) → ส่วน **Phase 6**
| Request | ผลที่ต้องได้ |
|---|---|
| Vocabulary (`category=Cafe`) | 6 คำ (latte, small, large, to go, for here, coffee) พร้อมคำอ่านภาษาไทยและความหมายไทย |
| Progress | GrammarVocabulary **67** (3 ครั้ง), Listening/Reading/Speaking 100, Writing ไม่มีข้อมูล; mistakes อันดับแรก **Politeness 1**; vocabulary learned 5, due 5 |
| Review queue | `dueCount 5`, ทุกคำมี options 4 ข้อ |
| Answer first card | `correct: true`, `box 2`, `masteryScore 25`, `nextReviewAt` อีก 2 วัน |
| Recommendations | `Review`: "มีคำศัพท์ที่ถึงเวลาทบทวน 4 คำ (กด R)" |

### 10.2 รอบที่ 2: Unity
1. `git pull` → เปิด Unity → Console ไม่มี error สีแดง
2. เมนู **Language Quest → Create Home Test Scene** (สร้างทับ) — Boot ไม่ต้องสร้างใหม่
3. รัน API → เปิด `Boot.unity` → Play → สมัครด้วย **email ใหม่**

| ทดสอบ | ผลที่ต้องได้ |
|---|---|
| กด **P** ก่อนทำเควสต์ | หน้า "ความก้าวหน้า": ทักษะ 5 ด้าน "ยังไม่มีข้อมูล", แนะนำ Order Coffee |
| กด **R** ก่อนทำเควสต์ | "ยังไม่มีคำศัพท์ในคลัง..." |
| ทำ Order Coffee กับ Mia (ตอบขั้นที่ 3 ผิด 1 ครั้ง) แล้วกด **P** | แถบคะแนน เช่น `[####################]  100  การฟัง`, ไวยากรณ์และคำศัพท์ 67, ข้อผิดพลาด: ความสุภาพ 1, ถึงเวลาทบทวน 5 + ปุ่ม "ทบทวนคำศัพท์ตอนนี้" |
| กด **R** (หรือปุ่มทบทวน) | การ์ดคำ เช่น `to go   ทู โกว` + ความหมายไทย 4 ตัวเลือก; H แสดงประโยคตัวอย่าง |
| ตอบถูก / ผิด | เขียว "ถูกต้อง!" / แดง "ยังไม่ถูก" + คำ = ความหมาย, ตัวอย่าง, ความแม่นยำ %, เวลาทบทวนครั้งถัดไป (เวลาไทย) |
| ครบ 5 คำ | สรุป "ตอบถูก x/5 คำ"; กด R อีกครั้ง → "ยังไม่มีคำที่ถึงเวลาทบทวน · ครั้งถัดไป ..." |
| ระหว่างหน้าจอทบทวน/ความก้าวหน้า | ตัวละครไม่เดิน, Esc ปิดได้ |

### 10.3 Unity tests
EditMode → Run All: **14** ผ่าน · PlayMode → Run All: **10** ผ่าน

### 10.4 Phase 6 Acceptance Checklist
| # | เกณฑ์ | วิธีตรวจ | ผ่าน? |
|---|---|---|---|
| 1 | Migration + test .NET ผ่าน, CI เขียว | ข้อ 10.1 / PR | ☐ |
| 2 | คำตอบในเควสต์บันทึกทักษะ/ข้อผิดพลาด/คำศัพท์ถูกต้อง | ข้อ 10.1 | ☐ |
| 3 | ทบทวนคำศัพท์ (spaced repetition) ทำงานทั้ง API และ Unity | ข้อ 10.1–10.2 | ☐ |
| 4 | หน้าความก้าวหน้าแสดงทักษะ 5 ด้าน + คำแนะนำ | ข้อ 10.2 | ☐ |
| 5 | Unity EditMode + PlayMode tests ผ่าน | ข้อ 10.3 | ☐ |

**เงื่อนไขเข้า Phase 7 (AI & Voice):** ข้อ 1–5 ผ่าน

ดูเหตุผลการตัดสินใจที่ `docs/Architecture/phase-6-decisions.md`

## 11. Phase 7 — AI & Voice (โหมดออฟไลน์)

ตอนนี้ยังไม่ใช้ผู้ให้บริการ AI/เสียงจริง: ไม่มี key ไม่มีค่าใช้จ่าย NPC ตอบตามบทของฉาก (ดู `docs/Architecture/phase-7-decisions.md`)

### 11.1 Backend
ดับเบิลคลิก `scripts/start-api.cmd` (apply migration `AddAiUsage` ให้เอง) แล้วใช้ส่วน **Phase 7** ใน `LanguageQuest.Api.http`
| Request | ผลที่ต้องได้ |
|---|---|
| AI status | `chatProvider: offline`, `chatMode: scripted`, เสียงทั้งสองเป็น `false` |
| Chat start | Mia ทักทาย, `nodeId: greet`, `remainingToday: 200` |
| ข้อความนอกเรื่อง | `understood: false`, Mia ถามซ้ำ, `remainingToday: 199` |
| สั่งด้วยคำของตัวเอง | `quality: best`, `nodeId: size` |
| Synthesize | `503 speech_unavailable` |

### 11.2 Unity
1. Console ไม่มี error → เมนู **Language Quest → Create Home Test Scene** (สร้างทับ)
2. Boot → Play → เข้าสู่ระบบ → เดินไปหา Mia: ป้ายต้องเป็น `[E] คุยกับ Mia    [F] คุยอิสระ`

| ทดสอบ | ผลที่ต้องได้ |
|---|---|
| กด **F** | Mia ทักทาย + คำแปลไทย + คำใบ้ "ลองพูด เช่น ..." + ช่องพิมพ์ + "โหมดออฟไลน์ · วันนี้เหลือ 200 ข้อความ" |
| พิมพ์ `what time is it` | แดง "NPC ยังไม่เข้าใจ ลองพูดใหม่", Mia ถามซ้ำ |
| พิมพ์ `latte please` | เขียว "ยอดเยี่ยม!", Mia ถามขนาด |
| `small please` → `to go please` → `here you are` | จบบทสนทนา ปุ่ม "จบบทสนทนา" |
| Esc ระหว่างคุย | ปิดได้ ตัวละครเดินต่อได้ |
| ไม่มีปุ่มไมค์ / ฟังเสียง | (เสียงยังปิดอยู่) |

### 11.3 Unity tests
EditMode → Run All: **17** ผ่าน · PlayMode → Run All: **10** ผ่าน

### 11.4 Phase 7 Acceptance Checklist
| # | เกณฑ์ | ผ่าน? |
|---|---|---|
| 1 | Migration + test .NET ผ่าน, CI เขียว | ☐ |
| 2 | AI gateway: NPC ตอบเฉพาะในฉาก, fallback เมื่อ provider ล่ม/ช้า, โควตารายวัน | ☐ |
| 3 | Speech adapters: endpoint พร้อม, ออฟไลน์ตอบ 503, Unity ซ่อนปุ่มเสียง | ☐ |
| 4 | Unity คุยอิสระ (F) ทำงานครบตามข้อ 11.2 | ☐ |
| 5 | Unity EditMode + PlayMode tests ผ่าน | ☐ |
| 6 | ไม่มี key ใน git / Unity | ☐ |

**เงื่อนไขเข้า Phase 8 (Polish & release):** ข้อ 1–6 ผ่าน

## 12. Phase 8A — Gamification & Polish

### 12.1 Backend
ดับเบิลคลิก `scripts/start-api.cmd` (apply migration `AddAchievements`) → ส่วน **Phase 8** ใน `LanguageQuest.Api.http`
| Request | ผลที่ต้องได้ |
|---|---|
| Achievements (บัญชีที่ทำ Order Coffee แล้ว) | 6 รายการ, FIRST_QUEST และ WORDS_5 `earned: true` |
| Dashboard | เควสต์สำเร็จ 1, คำศัพท์ 5, ความสำเร็จ ≥ 2/6 |

### 12.2 Unity (สร้าง Home_Test ใหม่ก่อน)
| ทดสอบ | ผลที่ต้องได้ |
|---|---|
| ทำ Order Coffee ให้จบ (บัญชีใหม่) | ผลเควสต์มีบรรทัด "ปลดล็อกความสำเร็จ: เควสต์แรก (+20 EXP) · นักสะสมคำศัพท์ (+10 EXP)", HUD EXP 80 |
| คุยอิสระกับ Mia จนจบ (F) | "ปลดล็อกความสำเร็จ: คุยเก่ง (+20 EXP) · เลเวลอัป (+10 EXP)", HUD Lv 2 |
| กด **P** | บรรทัดบน: Lv / EXP / ความสำเร็จ x/6 / สถิติ + ปุ่ม "ดูความสำเร็จ" → รายการ `[สำเร็จ]` / `[2/10]` + "กลับไปหน้าความก้าวหน้า" |
| กด **O** | เปลี่ยนขนาดตัวอักษร (เล็ก → กลาง → ใหญ่ → ใหญ่มาก) เห็นผลทันที, ปิด/เปิดคำแปลไทย; ออกจาก Play แล้วเข้าใหม่ค่ายังอยู่ |
| Console | ไม่มีคำเตือน UAL0013 |

### 12.3 Unity tests
EditMode → Run All: **20** ผ่าน · PlayMode → Run All: **10** ผ่าน

## 13. Phase 8B — QA & Release v1.0.0

### 13.1 Build Windows
1. เปิด API: ดับเบิลคลิก `scripts/start-api.cmd`
2. Unity → เมนู **Language Quest → Build Windows (x64)** (ครั้งแรกใช้ ~7 นาทีเพราะ compile shader) → Explorer เปิด `Builds\Windows`
3. ดับเบิลคลิก `LanguageQuest.exe` → เข้าสู่ระบบ → เล่นได้เหมือนใน Unity (HUD มุมซ้ายบนแสดง `Language Quest 1.0.0 (MVP)`)

> `Builds/` ไม่อยู่ใน git — สร้างใหม่ได้ทุกเมื่อด้วยเมนูเดิม

### 13.2 QA (handoff §15) — อยู่ใน test อัตโนมัติ
| เรื่อง | Test |
|---|---|
| Save/restore | `QaScenarioTests.Progress_is_saved_on_the_server_and_restored_after_signing_in_again` |
| Duplicate requests / เน็ตหลุดแล้วส่งซ้ำ | `QaScenarioTests.Requests_repeated_after_a_lost_response_change_nothing_twice`, `ApiRetryPolicyTests` |
| API failure | `QaScenarioTests.Database_failures_return_503_…`, `HealthEndpointTests` |

รายละเอียด release, MVP checklist และ known issues: `docs/Release/v1.0.0-mvp.md`


## 14. MVP2 M2.1 — Quest Engine (เนื้อหาแบบ data-driven + Quest Board)

### 14.1 เล่น
1. เปิด API: ดับเบิลคลิก `scripts/start-api.cmd`. ตอนเริ่ม API จะ migrate ฐานข้อมูลและนำเข้าเควสต์จาก `content/` เอง (Development)
2. Unity → **Language Quest → Create Home Test Scene** → Play (เริ่มจาก Boot แล้วเข้าสู่ระบบ)
3. กด **Q** เพื่อเปิดกระดานเควสต์ → เลือกระดับ → เลือกเควสต์ → ดูรายละเอียด → เริ่มเควสต์ (ใช้ปุ่ม 1–9 หรือคลิก)
4. เควสต์ที่เล่นได้ตอนนี้ (อีก 7 เควสต์แสดงเป็น "เร็วๆ นี้" ไว้ทำใน M2.2):
   - **A1-HOME-001**: มีขั้นจับคู่คำและเรียงประโยค
   - **A1-HOME-003**: ปลดล็อกเมื่อผ่าน A1-HOME-001 แล้ว และมีขั้นฟัง (ตอนนี้แสดงเป็นข้อความแทนเสียง)
   - **A1-CITY-001**: Order Coffee (คุยกับ Mia ได้เหมือนเดิม)

### 14.2 เพิ่มหรือแก้เควสต์
- แก้ไฟล์ `content/en/quests/<CEFR>/<CODE>.json`. ชื่อไฟล์ต้องตรงกับ `questCode`
- ถ้าแก้เนื้อหา ต้องเพิ่ม `contentVersion` ด้วย ไม่อย่างนั้น API จะไม่ยอมนำเข้า
- ตรวจไฟล์ก่อน commit: `dotnet test server/tests/LanguageQuest.Infrastructure.Tests --filter Repository_content_is_valid`
- ถ้ามีไฟล์ใดไม่ถูกต้อง ระบบจะไม่เขียนอะไรลงฐานข้อมูลเลย และ API จะไม่เริ่มทำงาน พร้อมบอกว่าไฟล์ไหนผิดตรงไหน

รายละเอียดการตัดสินใจและข้อจำกัดที่รู้แล้ว: `docs/MVP2/M2.1-decisions.md`

## 15. MVP2 M2.2 — เนื้อหา A1–A2 (23 เควสต์)

- กด **Q** เพื่อดูเควสต์ A1 (12) และ A2 (11) โซนใหม่ **TRAVEL** มีสนามบิน โรงแรม และจุดบริการทัวร์
- เริ่มเล่นได้ 2 ทาง: **A1-HOME-001** (แซม) หรือ **A1-CITY-001** (มีอา) เควสต์ถัดไปจะปลดล็อกตามลำดับของแต่ละโซน
- คำศัพท์จากขั้น "เรียนคำศัพท์" จะเข้าคลังทบทวน (R) เมื่อผ่านขั้นนั้นแล้ว
- เอกสารสำหรับตรวจเนื้อหา: `docs/MVP2/content-review.md` (สร้างใหม่ได้ด้วย `python tools/content_review.py`)
- รายละเอียดการตัดสินใจ: `docs/MVP2/M2.2-decisions.md`

## 16. MVP2 M2.3 — การประเมินผลและความก้าวหน้า

- **เกณฑ์ผ่าน:** เควสต์ทั่วไปต้องได้ 70 คะแนน ด่านทดสอบต้องได้ 75 คะแนน
  - คะแนนคิดจาก 100 − 10 × จำนวนครั้งที่ตอบผิด
  - ถ้าไม่ผ่าน จะไม่ได้รับรางวัล กด "ลองใหม่ตั้งแต่ขั้นแรก" ได้ทันที หรือเลือกเควสต์นั้นจากกระดาน Q อีกครั้ง
- **หน้าผลลัพธ์:** แสดงคะแนนแยกตามด้าน (คิดจากการตอบครั้งแรกของแต่ละขั้น) จุดเด่น สิ่งที่ควรฝึก และ "ดูคำตอบตัวอย่าง"
- **ด่านทดสอบ:**
  - **A1-CITY-004 First Day in Town** ต้องผ่านก่อนจึงจะเล่นเควสต์ A2 ได้
  - **A2-TRAVEL-003 Plan a Weekend Trip** ต้องผ่านก่อนจึงจะเล่นเควสต์ B1 ได้
- **หน้าความก้าวหน้า (P):** แสดง 7 ทักษะ คือ ฟัง พูด อ่าน เขียน คำศัพท์ ไวยากรณ์ และความเหมาะสมในการสื่อสาร
- รายละเอียดการตัดสินใจ: `docs/MVP2/M2.3-decisions.md`

## 17. MVP2 M2.4 — เนื้อหา B1–B2 (21 เควสต์ + ด่านทดสอบ 2 ด่าน)

- **B1 (12 เควสต์):** แก้ปัญหาการจอง ตกเครื่องต่อ เหตุฉุกเฉิน เล่าประสบการณ์ แสดงความเห็น อธิบายขั้นตอน แจ้งปัญหาไอที ประชุมทีม เขียนอีเมล บอกทักษะ สัมภาษณ์งาน
  - ด่านทดสอบ **B1-OFFICE-004 Your First Work Assignment** ต้องผ่านก่อนจึงจะเล่น B2 ได้
- **B2 (11 เควสต์):** นำประชุม แย้งอย่างมืออาชีพ นำเสนอผล รับคำติชม รับบรีฟลูกค้า ต่อรองราคา รับเรื่องร้องเรียน สัมภาษณ์แบบ STAR เขียนข้อเสนอ ความเข้าใจผิดทางวัฒนธรรม
  - ด่านทดสอบ **B2-BIZ-004 Client Project Review**
- **โลก:** โซนใหม่ CAREER (ศูนย์อาชีพ ห้องสัมภาษณ์) และ BUSINESS (สำนักงานลูกค้า สำนักงานผู้ขาย) และ NPC ใหม่ 11 ตัว
- รายละเอียดการตัดสินใจ: `docs/MVP2/M2.4-decisions.md`

## 18. MVP2 M2.5 — คุยกับ NPC แบบโรลเพลย์ (เลือกหรือพิมพ์)

- **ขั้นโรลเพลย์:** คุยกับ NPC ตามสถานการณ์ทีละประโยค เลือกคำตอบจากตัวเลือก หรือกด "✍ พิมพ์คำตอบเอง"
  - A1–A2 มีตัวเลือกให้ทุกประโยค · B1 พิมพ์ก่อน มีตัวเลือกช่วยเมื่อตอบไม่ผ่าน · B2–C1 พิมพ์อิสระ มีคำใบ้และตัวเลือกเมื่อตอบไม่ผ่านหลายครั้ง
  - ตอบได้ประโยคละ 3 ครั้ง ถ้ายังไม่ผ่านจะแสดงคำตอบตัวอย่างแล้วไปต่อ
- **มีใน:** My Family (A1-HOME-002) และด่านทดสอบทุกระดับ
- **ความปลอดภัย:** ข้อความที่มีข้อมูลส่วนตัว ชวนนัดเจอ คำสั่งแปลก ๆ ถึง AI หรือคำไม่สุภาพ จะไม่ถูกนำไปตรวจหรือเก็บ และ NPC จะพากลับเข้าเรื่อง
- **ยังไม่มีเสียง:** ทุกบทเล่นด้วยการเลือกและพิมพ์
- รายละเอียดการตัดสินใจ: `docs/MVP2/M2.5-decisions.md`

## 19. MVP2 M2.6 — เนื้อหา C1 และแคปสโตน

- **C1 (10 เควสต์):** สรุปให้ผู้บริหาร ไกล่เกลี่ยความขัดแย้ง เจรจาหลายประเด็น นำเสนอกลยุทธ์ต่อบอร์ด สื่อสารภาวะวิกฤต สัมภาษณ์ตำแหน่งผู้นำ ปกป้องข้อเสนอ วิเคราะห์ข้อโต้แย้ง โน้มน้าวอย่างนุ่มนวล
  - แคปสโตน **C1-BIZ-004 Global Business Challenge** รวมทุกทักษะไว้ในสถานการณ์เดียว
  - ทุกเควสต์ C1 จบด้วยโรลเพลย์แบบพิมพ์อิสระ
- **ครบเส้นทาง A1–C1:** 58 เควสต์ เล่นได้ทั้งหมดด้วยการเลือกและพิมพ์
- **ตรวจคุณภาพเนื้อหา:** `python3 tools/content_qa.py` → `docs/MVP2/qa-report.md`
- รายละเอียดการตัดสินใจ: `docs/MVP2/M2.6-decisions.md`

## 20. MVP2 M2.7 — ตรวจรับรุ่น v2.0.0

- **ลบบัญชี:** ตั้งค่า (O) → "ลบบัญชีและข้อมูลทั้งหมด" → ยืนยัน → พิมพ์รหัสผ่าน (ซ่อนตัวอักษร) ข้อมูลทั้งหมดถูกลบจากเซิร์ฟเวอร์
- **Build Windows 2.0.0:** เมนู Language Quest → Build Windows (x64)
- **หลักฐานการทดสอบและเช็กลิสต์:** `docs/Release/v2.0.0-mvp2.md`
- รายละเอียดการตัดสินใจ: `docs/MVP2/M2.7-decisions.md`

## 21. โลกในเกม — ครบ 7 โซน

- เมนู **Language Quest → Create Home Test Scene** สร้างเมืองทั้งเมือง: บ้าน โรงเรียน ในเมือง การเดินทาง ออฟฟิศ ศูนย์อาชีพ ย่านธุรกิจ
  - ทุกสถานที่เป็นอาคารมีประตู ป้ายชื่อไทย/อังกฤษ และมี NPC ทั้ง 33 ตัวยืนอยู่ในที่ของตัวเอง
- กด **M** เพื่อเดินทางไปโซนอื่นทันที · มุมซ้ายบนบอกว่าอยู่ที่ไหน
- ต้องกดสร้างฉากใหม่หนึ่งครั้งบนเครื่องที่มี Unity · รายละเอียด: `docs/MVP2/world-zones.md`

## 22. โลกครบขึ้น — ตกแต่งทุกโซน, โรลเพลย์ทุกเควสต์, บริการชุมชน

- ทุกเควสต์ (62 เควสต์) จบด้วยโรลเพลย์สั้น ๆ เลือกคำตอบหรือพิมพ์เอง (ยังไม่ใช้เสียง)
- โซนใหม่ **บริการชุมชน**: คลินิก ธนาคาร ไปรษณีย์ และ **ห้องสมุด** ในโรงเรียน
  - NPC ใหม่ 4 ตัว และเควสต์ใหม่ 4 เควสต์: ห้องสมุด (A1), หาหมอ (A2), ไปรษณีย์ (A2), เปิดบัญชีธนาคาร (B1)
- ตกแต่งฉาก (ยังเป็นกล่องแทนของจริง):
  - ผนังแต่ละโซนคนละสี มีหลังคา และหลังคาจะหายเมื่อเดินเข้าไปในอาคาร
  - เฟอร์นิเจอร์ตามประเภทสถานที่ในทุกอาคาร, ต้นไม้ เสาไฟ ม้านั่งริมถนน
- ต้องกด **Language Quest → Create Home Test Scene** ใหม่หนึ่งครั้ง · รายละเอียด: `docs/MVP2/world-zones.md`
