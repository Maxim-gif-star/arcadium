param(
    [string]$B64Dir = 'C:\Users\kravt\AppData\Local\Cursor\AgentStores\cursor_agent_stores\bc-f5e612c6-d531-487c-879b-a921e4172131\files\internal\cutscene-b64'
)

$proj = Split-Path -Parent $PSScriptRoot
$map = @{
    'cutscene-near-death-bracelet.jpg.b64'   = 'cs_near_death_bracelet.jpg'
    'cutscene-second-personality.jpg.b64'    = 'cs_second_personality.jpg'
    'cutscene-krosh-intro.jpg.b64'           = 'cs_krosh_backdrop.jpg'
}
$v2 = Join-Path $proj 'Assets\Arcadium\Art\v2\Cutscenes'
New-Item -ItemType Directory -Force $v2 | Out-Null

foreach ($k in $map.Keys) {
    $src = Join-Path $B64Dir $k
    if (-not (Test-Path $src)) { Write-Warning "missing: $src"; continue }
    $bytes = [Convert]::FromBase64String((Get-Content $src -Raw))
    [IO.File]::WriteAllBytes((Join-Path $proj ('Assets\Resources\' + $map[$k])), $bytes)
    [IO.File]::WriteAllBytes((Join-Path $v2 ($k -replace '\.b64$', '')), $bytes)
    Write-Host ("imported " + $map[$k] + " (" + $bytes.Length + " bytes)")
}
