param(
    [ValidateSet('mysql', 'sqlserver')][string]$Provider = 'mysql',
    [ValidateSet('python', 'dotnet')][string]$Backend = 'dotnet'
)
$ErrorActionPreference = 'Stop'
$pythonProject = Join-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) 'FileuploaderServerPython'
& (Join-Path $pythonProject '.venv\Scripts\python.exe') (Join-Path $pythonProject 'scripts\run_backend.py') --provider $Provider --backend $Backend
exit $LASTEXITCODE
