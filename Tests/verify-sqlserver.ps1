param(
    [string]$PythonRoot = (Join-Path $PSScriptRoot '../../FileuploaderServerPython')
)
$ErrorActionPreference = 'Stop'
$PythonRoot = [IO.Path]::GetFullPath($PythonRoot)
$PythonExecutable = Join-Path $PythonRoot '.venv/Scripts/python.exe'
$Runner = Join-Path $PythonRoot 'scripts/verify_sqlserver.py'
if (!(Test-Path -LiteralPath $PythonExecutable) -or !(Test-Path -LiteralPath $Runner)) {
    throw 'The sibling Python project and its virtual environment are required.'
}
& $PythonExecutable $Runner --dotnet-root ([IO.Path]::GetFullPath((Join-Path $PSScriptRoot '..')))
exit $LASTEXITCODE
