param([string]$TheCoinGameDir)
$ErrorActionPreference = 'Stop'
$testRoot = $PSScriptRoot
$repoRoot = Split-Path $testRoot
if (!$TheCoinGameDir) {
    $propsPath = Join-Path $repoRoot 'Build.Local.props'
    if (Test-Path -LiteralPath $propsPath) {
        [xml]$props = Get-Content -LiteralPath $propsPath -Raw
        $TheCoinGameDir = [string]$props.Project.PropertyGroup.TheCoinGameDir
    }
}
if (!$TheCoinGameDir) { throw 'Supply -TheCoinGameDir or configure Build.Local.props first.' }
$managed = Join-Path $TheCoinGameDir 'TheCoinGame_Data\Managed'
$loader = Join-Path $TheCoinGameDir 'MelonLoader\net472'
$sourceRoot = Join-Path $repoRoot 'TheCoinGameVR'
$compiler = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$facade = Join-Path ${env:ProgramFiles(x86)} 'Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8\Facades\netstandard.dll'
$executable = Join-Path $testRoot 'MotionFoundationTests.exe'
& $compiler /nologo "/out:$executable" "/reference:$managed\UnityEngine.CoreModule.dll" "/reference:$facade" "/reference:$loader\0Harmony.dll" `
    "$testRoot\MotionFoundationTests.cs" "$sourceRoot\MotionControlGate.cs" `
    "$sourceRoot\MotionActionTransitions.cs" "$sourceRoot\MotionPromptLabels.cs" "$sourceRoot\VrHeldItemMath.cs" "$sourceRoot\StockDragIL.cs" "$sourceRoot\VrHandPoseMath.cs" "$sourceRoot\VrArcadeMath.cs"
if ($LASTEXITCODE -ne 0) { throw 'Test compilation failed' }
& $executable $managed $loader
if ($LASTEXITCODE -ne 0) { throw 'Motion foundation tests failed' }
