$ErrorActionPreference = 'Stop'
$exe = Join-Path $PSScriptRoot 'DynamicIsland.exe'
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) {
    $exe = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot 'bin\SpotifyLocal\DynamicIsland.exe')).Path
}
$manifest = Join-Path (Split-Path -Parent $exe) 'music-host.json'
$hostName = 'com.dynamicisland.music'
$data = [ordered]@{
    name = $hostName
    description = 'Dynamic Island music controls'
    path = $exe
    type = 'stdio'
    allowed_origins = @('chrome-extension://pcbdcnkfacjkmifhegfnciiblpijebhb/')
}
[IO.File]::WriteAllText($manifest, ($data | ConvertTo-Json), [Text.UTF8Encoding]::new($false))
foreach ($browser in 'Google\Chrome','Microsoft\Edge') {
    $key = [Microsoft.Win32.Registry]::CurrentUser.CreateSubKey("Software\$browser\NativeMessagingHosts\$hostName")
    try {
        $key.SetValue('', $manifest)
        if ($key.GetValue('') -ne $manifest) { throw 'Native messaging registration failed' }
    } finally { $key.Dispose() }
}
Write-Output "Registered $manifest"
