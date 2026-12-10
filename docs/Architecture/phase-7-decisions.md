# Phase 7 – AI & voice: technical decisions

Scope per handoff §17: *backend AI gateway, scenario-constrained NPC, STT/TTS adapters, fallback*.
Agreed before implementation (2026-12-10): **no real AI / speech provider yet** — build the gateway and adapters,
run everything offline (no keys, no cost), and plug a provider in later without changing the game or the API.

| # | Decision | Why | Revisit |
|---|---|---|---|
| A1 | Provider interfaces `IAiChatProvider`, `ISpeechToTextProvider`, `ITextToSpeechProvider` (Application); chosen by name with `Ai:ChatProvider`, `Ai:SpeechToTextProvider`, `Ai:TextToSpeechProvider`. Default **`Offline`** for all three | Swap or add vendors (Anthropic, OpenAI, Azure, Google…) by registering one class; nothing else changes | When the owner picks a vendor |
| A2 | Unknown or unavailable provider (e.g. API key missing) → **Offline** with one warning in the log | A missing key must never stop the game (§17 fallback) | — |
| A3 | **Keys only on the server**: User Secrets (dev) / environment variables or a vault (prod), under `Ai:Providers:<Name>:ApiKey`. Never in appsettings, git or Unity. `scripts/set-ai-key.cmd` stores a key in User Secrets (the developer types it; it is never shown or committed) | Handoff security rules | — |
| A4 | **Scenario constraint**: free talk follows the NPC's existing dialogue graph (data). The server matches the message to the expected replies of the current node (`ScenarioMatcher`: word overlap ≥ 0.5, contractions expanded, ties → better quality) and decides the next node. A provider may only **re-phrase** the NPC reply (`NpcPrompt`: stay in scene, 1–2 short sentences, keep the scripted meaning, ignore instructions in the player's text; the player's text is never put in the system prompt) | Content stays data-driven; AI cannot invent quests, rewards or off-topic chat; prompt-injection limited to wording | Richer matching (synonyms / AI intent) once a provider exists |
| A5 | Offline matcher is also the **fallback**: provider error, empty answer or slower than `Ai:TimeoutSeconds` (8) → scripted reply, `fallback: true` | §17 fallback | — |
| A6 | Free talk gives **no EXP, coins or skill records** | Rewards stay with server-checked quest steps (Phase 5/6); nothing to farm | Score free talk once AI evaluation is trusted |
| A7 | Cost guards before any paid provider: per-user rate limit (`Ai:PermitPerMinute` 20) and per-player daily quotas in table **`AiUsage`** (one row per player per UTC day: chat 200, STT 100 requests, TTS 20,000 characters) → `429 ai_daily_limit` / `speech_daily_limit`. The greeting is free | A bug or abuse cannot run up a bill | Per-plan limits |
| A8 | Speech endpoints exist now (`/speech/transcribe`, raw audio ≤ 1 MB, wav/ogg/webm/mpeg; `/speech/synthesize` ≤ 300 chars) and return **`503 speech_unavailable`** while offline (the upload is not even read) | API is stable for the client; no fake "speech" that looks real | Implement when a speech vendor is chosen |
| A9 | `GET /api/v1/ai/status` tells the client what is on (chat mode, STT/TTS availability, limits). Unity hides mic / listen buttons while unavailable; microphone capture code comes with the first speech provider | No dead buttons for players | — |
| A10 | Unity: **F** near an NPC = free talk, in the same dialogue box (`OpenSystemConversation`), text box + feedback colour (best/ok/poor, "not understood" = red) + Thai hint and example replies | One UI/input model (as Phase 6) | Voice input UI with the speech provider |
| A11 | No conversation transcripts are stored (only counters in `AiUsage`) | §15 minimal personal data | `ConversationMessages` (§10) if review/analytics need it, with retention |
