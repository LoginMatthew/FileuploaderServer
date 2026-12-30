param(
    [ValidateSet('initialize', 'check', 'run-python', 'run-dotnet')]
    [string]$Action = 'run-dotnet'
)

$ErrorActionPreference = 'Stop'
$pythonProject = Join-Path (Split-Path (Split-Path $PSScriptRoot -Parent) -Parent) 'FileuploaderServerPython'
$pythonExecutable = Join-Path $pythonProject '.venv\Scripts\python.exe'
$demoHelper = Join-Path $pythonProject 'scripts\sqlserver_demo.py'

if (-not (Test-Path -LiteralPath $pythonExecutable) -or -not (Test-Path -LiteralPath $demoHelper)) {
    throw 'Keep the Python repository beside this repository and install its .venv with the sqlserver extra.'
}

& $pythonExecutable $demoHelper $Action
exit $LASTEXITCODE
