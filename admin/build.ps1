param(
    [string]$Output = (Join-Path $PSScriptRoot 'IBMs_Admin.exe'),
    [string]$SeedSha
)
$ErrorActionPreference = 'Stop'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path -LiteralPath $compiler)) {
    $compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
$compileArgs = @(
    '/nologo', '/target:winexe', '/optimize+', '/codepage:65001',
    ('/out:' + [IO.Path]::GetFullPath($Output)),
    '/r:System.Windows.Forms.dll', '/r:System.Drawing.dll', '/r:System.Web.Extensions.dll',
    '/r:System.Net.Http.dll', '/r:Microsoft.VisualBasic.dll'
)
if ($SeedSha) {
    if ($SeedSha -notmatch '^[0-9a-f]{40}$') { throw 'Informe o SHA do blob de ibms.json.' }
    $data = Join-Path (Split-Path $PSScriptRoot) 'ibms.json'
    $sha = Join-Path ([IO.Path]::GetTempPath()) ([IO.Path]::GetRandomFileName())
    [IO.File]::WriteAllText($sha, $SeedSha, [Text.Encoding]::ASCII)
    $compileArgs += @("/resource:$data,Ibms.seed.json", "/resource:$sha,Ibms.seed.sha")
}
try {
    $sources = Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | ForEach-Object FullName
    & $compiler @compileArgs @sources
    if ($LASTEXITCODE -ne 0) { throw "Falha na compilação (código $LASTEXITCODE)." }
} finally {
    if ($SeedSha) { Remove-Item -LiteralPath $sha -ErrorAction SilentlyContinue }
}
