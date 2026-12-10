# LANGUAGE QUEST — Phase 1–2: Foundation + Core backend

เกม 3D Life-Sim + RPG สำหรับเรียนภาษา (ดูขอบเขตเต็มใน *Language Quest Development Handoff v1.0*)
Repository นี้อยู่ที่ **Phase 2**: Phase 1 (โครง repo, .NET solution แบบ layered, EF Core + SQL Server, Health endpoint, Unity เรียก API ผ่าน HTTPS) + Phase 2 (Core tables, seed data, Auth และ API ผู้เล่น/ภาษา/โลก/เควสต์ — ดูข้อ 6)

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

> สคริปต์ Unity อยู่ใน repo แล้ว แต่ไฟล์ `ProjectSettings/` และ `Packages/` ต้องให้ Unity Hub สร้างตามเวอร์ชัน Editor ของคุณ

### 3.1 สร้าง Unity project (ครั้งแรกครั้งเดียว)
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
