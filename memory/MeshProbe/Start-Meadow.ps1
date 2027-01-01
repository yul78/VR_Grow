param([Parameter(Mandatory=$true)][string]$Project,
      [switch]$CheckOnly)
$ErrorActionPreference='Stop'
$root=(Resolve-Path -LiteralPath $Project).Path
$probe=Join-Path $root 'Converted\MeadowLab'
$exe=(Get-Item -LiteralPath "$probe\Build\MemoryLink.exe").FullName
$texture=(Get-Item -LiteralPath "$root\Converted\Meadow-Path\ground.png").FullName
$scene=(Get-Item -LiteralPath "$root\Converted\Meadow-Path\scene.spz").FullName
$meta=(Get-Content -LiteralPath "$root\Converted\Meadow-Path\scene.json" -Raw | ConvertFrom-Json).memoryPair
if((Get-FileHash -LiteralPath $texture).Hash -ne (Get-Content -LiteralPath "$root\Converted\Meadow-Path\ground.sha256" -Raw).Trim() -or
   (Get-FileHash -LiteralPath $scene).Hash -ne $meta.spzSha256 -or
   (Get-FileHash -LiteralPath "$root\Converted\Meadow-Path\scene.protect").Hash -ne $meta.protectionSha256){
    throw 'Meadow scene pairing failed'
}
& "$probe\Windows.ps1" -VerifyPlayer
$assembly=[Text.Encoding]::ASCII.GetString([IO.File]::ReadAllBytes("$probe\Build\MemoryLink_Data\Managed\Assembly-CSharp.dll"))
if(!$assembly.Contains("Pavement`0")){throw 'Pavement component missing'}
$dir=Get-Item -Force -LiteralPath "$root\Acceptance"
if($dir.Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Linked acceptance directory'}
$log=Join-Path $dir.FullName ('MeadowMesh-'+[guid]::NewGuid().ToString('N')+'.log')
$arguments='-renderStats -sceneFile "'+$scene+'" -roadTexture "'+$texture+'" -logFile "'+$log+'"'
if($CheckOnly){Write-Output "Mesh player checked, $($meta.count) points";return}
if(Get-Process MemoryLink -ErrorAction SilentlyContinue){throw 'Close the existing player first'}
if(!(Get-Process OVRServer_x64 -ErrorAction SilentlyContinue)){throw 'Start Quest Link first'}
$player=Start-Process -FilePath $exe -ArgumentList $arguments -WorkingDirectory $probe -PassThru
Write-Output "Mesh player $($player.Id), log $log"
