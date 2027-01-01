param([Parameter(Mandatory=$true)][string]$Project)
$ErrorActionPreference='Stop'
$src=(Resolve-Path -LiteralPath $Project).Path
# The only write target is a separate, pre-initialized copy. Do not patch
# the user's working Unity tree or an existing build.
$dst=Join-Path $src 'Converted\MeshLab'
foreach($path in @('Converted','Converted\MeshLab','Converted\MeshLab\Assets','Converted\MeshLab\Assets\Resources','Converted\MeshLab\Assets\Editor','Converted\MeshLab\Packages')){
    if((Get-Item -LiteralPath (Join-Path $src $path) -Force).Attributes -band [IO.FileAttributes]::ReparsePoint){throw 'Linked workspace'}
}
if(Test-Path -LiteralPath (Join-Path $dst 'Build\MemoryLink.exe')){throw 'Use a new test copy'}
function Set-ProbeSource([string]$name,[hashtable]$changes){
    $target=Join-Path $dst $name
    $text=[IO.File]::ReadAllText((Join-Path $src $name))
    foreach($pair in $changes.GetEnumerator()){
        if(!$text.Contains($pair.Key)){throw "Unexpected input $name"}
        $text=$text.Replace($pair.Key,$pair.Value)
    }
    [IO.File]::WriteAllText($target,$text)
}
Copy-Item -LiteralPath "$PSScriptRoot\Pavement.cs" -Destination "$dst\Assets\Pavement.cs"
Copy-Item -LiteralPath "$PSScriptRoot\Pavement.shader" -Destination "$dst\Assets\Resources\Pavement.shader"
Set-ProbeSource 'Assets\LinkProbe.cs' @{
    'CloudView view;'='CloudView view; Pavement pavement; bool wallScene;'
    'var argv=Environment.GetCommandLineArgs();'='var argv=Environment.GetCommandLineArgs(); pavement=Pavement.Attach(view.transform,argv);'
    'stage.SetPositionAndRotation(transform.position,'='stage.SetPositionAndRotation(pavement ? pavement.Origin(transform.position) : transform.position,'
    'view.Install(packet);'='view.Install(packet); wallScene=pavement && pavement.Matches(packet.Source);'
    'view.Frame(cam,interact?'='if(pavement) pavement.Sync(valid && !layoutBlocked && photo.Visible && view.Ready && wallScene,photo.Immersive); view.Frame(cam,interact?'
    'marker.enabled=darkness<1;'='marker.enabled=!pavement && darkness<1;'
}
Set-ProbeSource 'Assets\Editor\MemoryBuild.cs' @{
    'new[]{"Memory","Marker"}'='new[]{"Memory","Marker","Pavement"}'
}
Set-ProbeSource 'Assets\Resources\Memory.shader' @{
    'if(c.w<=.025)'='if(c.w<=.025 || any(abs(c.xy)>1.6*c.w))'
}
Set-ProbeSource 'Packages\manifest.json' @{
    '"com.unity.modules.xr"'='"com.unity.modules.imageconversion":"1.0.0","com.unity.modules.xr"'
}
