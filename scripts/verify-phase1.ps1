<#
.SYNOPSIS
  Phase 1 verification for the Language Quest backend (Windows / PowerShell 7+ or Windows PowerShell 5.1).
.EXAMPLE
  ./scripts/verify-phase1.ps1                 # build + unit/integration tests (no SQL Server needed)
  ./scripts/verify-phase1.ps1 -WithDatabase   # + apply migration to LocalDB and run the SQL Server test
#>
param(
    [switch] $WithDatabase,
    [string] $SqlServer = "Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True"
)
$ErrorActionPreference = "Stop"
$server = Join-Path $PSScriptRoot "..\server"
Push-Location $server
try {
    function Step($name, [scriptblock] $block) {
        Write-Host "`n=== $name" -ForegroundColor Cyan
        & $block
        if ($LASTEXITCODE -ne 0) { throw "FAILED: $name (exit $LASTEXITCODE)" }
    }

    Step "dotnet SDK"         { dotnet --version }
    Step "tool restore"       { dotnet tool restore }
    Step "restore"            { dotnet restore LanguageQuest.sln }
    Step "build (Release)"    { dotnet build LanguageQuest.sln -c Release --no-restore }
    Step "model vs snapshot"  { dotnet ef migrations has-pending-model-changes --project LanguageQuest.Infrastructure --startup-project LanguageQuest.Api --no-build --configuration Release }

    if ($WithDatabase) {
        Step "database update (Development connection string)" {
            dotnet ef database update --project LanguageQuest.Infrastructure --startup-project LanguageQuest.Api --no-build --configuration Release
        }
        $env:LQ_TEST_SQLSERVER = $SqlServer
    }

    Step "test" { dotnet test LanguageQuest.sln -c Release --no-build }
    Write-Host "`nPhase 1 backend verification PASSED" -ForegroundColor Green
}
finally {
    Remove-Item Env:\LQ_TEST_SQLSERVER -ErrorAction SilentlyContinue
    Pop-Location
}
