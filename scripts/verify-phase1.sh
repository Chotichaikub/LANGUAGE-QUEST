#!/usr/bin/env bash
# Phase 1 backend verification (macOS / Linux / CI).
#   ./scripts/verify-phase1.sh
#   LQ_TEST_SQLSERVER="Server=localhost,1433;User ID=sa;Password=...;TrustServerCertificate=True" ./scripts/verify-phase1.sh
set -euo pipefail
cd "$(dirname "$0")/../server"
step() { echo; echo "=== $1"; shift; "$@"; }
step "dotnet SDK"        dotnet --version
step "tool restore"      dotnet tool restore
step "restore"           dotnet restore LanguageQuest.sln
step "build (Release)"   dotnet build LanguageQuest.sln -c Release --no-restore
step "model vs snapshot" dotnet ef migrations has-pending-model-changes --project LanguageQuest.Infrastructure --startup-project LanguageQuest.Api --no-build --configuration Release
step "test"              dotnet test LanguageQuest.sln -c Release --no-build
echo; echo "Phase 1 backend verification PASSED"
