#requires -Version 5.1
<#
.SYNOPSIS
    External E2E test for Dark Space Servers (master HTTP + relay TCP).

.DESCRIPTION
    Builds servers/DarkSpace.Servers (unless -NoBuild), starts real server processes on free
    loopback ports (never on the game default ports 27500/27501/27502), and exercises:
      * REST: healthz, create, clamping/sanitization, list, resolve, PATCH heartbeat, TTL expiry, DELETE
      * Relay (all mode): register, join x2, raw frame forwarding, targeted send, broadcast,
        peer joined/left events, monotonic connId, malformed JSON isolation, host disconnect,
        room close via DELETE
      * Separate --mode master (--public-host) and --mode relay (standalone)
    All processes and temp files (zz_mpB_*) are cleaned up in finally.

.EXAMPLE
    powershell -NoProfile -ExecutionPolicy Bypass -File servers\test-servers.ps1
#>
param(
    [switch]$NoBuild,
    [switch]$KeepLogs
)

$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Net.Http
[System.Net.ServicePointManager]::Expect100Continue = $false

$script:Passed = 0
$script:Failed = 0
$script:Root = Split-Path -Parent $PSScriptRoot
$script:Project = Join-Path $script:Root 'servers\DarkSpace.Servers\DarkSpace.Servers.csproj'
$script:Dll = Join-Path $script:Root 'servers\DarkSpace.Servers\bin\Release\net8.0\DarkSpace.Servers.dll'
$script:TempDir = Join-Path $env:TEMP 'zz_mpB_servers_test'
$script:Processes = New-Object System.Collections.ArrayList

function Check {
    param([string]$Name, [bool]$Condition, [string]$Detail = '')
    if ($Condition) {
        $script:Passed++
        Write-Host ("  [PASS] " + $Name)
    } else {
        $script:Failed++
        if ($Detail) { $Detail = ': ' + ($Detail -replace '\s+', ' ') }
        Write-Host ("  [FAIL] " + $Name + $Detail) -ForegroundColor Red
    }
}

function Section {
    param([string]$Title)
    Write-Host ("== " + $Title + " ==")
}

function Get-FreeTcpPort {
    $listener = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, 0)
    $listener.Start()
    $port = $listener.LocalEndpoint.Port
    $listener.Stop()
    return $port
}

function Start-Server {
    param([string[]]$Arguments, [string]$LogName)
    $outLog = Join-Path $script:TempDir ($LogName + '.out.log')
    $errLog = Join-Path $script:TempDir ($LogName + '.err.log')
    $allArgs = @($script:Dll) + $Arguments
    $proc = Start-Process -FilePath 'dotnet' -ArgumentList $allArgs -PassThru -WindowStyle Hidden -RedirectStandardOutput $outLog -RedirectStandardError $errLog
    [void]$script:Processes.Add($proc)
    return [pscustomobject]@{ Process = $proc; OutLog = $outLog; ErrLog = $errLog }
}

function Stop-Server {
    param($Server)
    if ($null -eq $Server) { return }
    try {
        $p = $Server.Process
        if ($p -and -not $p.HasExited) {
            Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
            try { $p.WaitForExit(3000) | Out-Null } catch { }
        }
    } catch { }
}

function Wait-Health {
    param([int]$Port, [int]$TimeoutSeconds = 15)
    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    $url = "http://127.0.0.1:$Port/healthz"
    while ((Get-Date) -lt $deadline) {
        try {
            $resp = Invoke-WebRequest -Uri $url -UseBasicParsing -TimeoutSec 2
            if ($resp.StatusCode -eq 200) { return $true }
        } catch { }
        Start-Sleep -Milliseconds 150
    }
    return $false
}

function New-ApiClient {
    param([int]$Port)
    $handler = New-Object System.Net.Http.HttpClientHandler
    $handler.UseProxy = $false
    $client = New-Object System.Net.Http.HttpClient($handler)
    $client.BaseAddress = New-Object System.Uri("http://127.0.0.1:$Port")
    $client.Timeout = [TimeSpan]::FromSeconds(6)
    return $client
}

function Invoke-Api {
    param($Client, [string]$Method, [string]$Path, [string]$JsonBody = '', [string]$HostToken = '')
    $httpMethod = New-Object System.Net.Http.HttpMethod($Method)
    $req = New-Object System.Net.Http.HttpRequestMessage($httpMethod, $Path)
    try {
        if (-not [string]::IsNullOrEmpty($JsonBody)) {
            $req.Content = New-Object System.Net.Http.StringContent($JsonBody, [System.Text.Encoding]::UTF8, 'application/json')
        }
        if (-not [string]::IsNullOrEmpty($HostToken)) {
            [void]$req.Headers.TryAddWithoutValidation('X-Host-Token', $HostToken)
        }
        $resp = $Client.SendAsync($req).GetAwaiter().GetResult()
        $text = $resp.Content.ReadAsStringAsync().GetAwaiter().GetResult()
        $json = $null
        if ($text) {
            try { $json = $text | ConvertFrom-Json } catch { }
        }
        return [pscustomobject]@{ Status = [int]$resp.StatusCode; Text = $text; Json = $json }
    } finally {
        $req.Dispose()
    }
}

function Connect-Relay {
    param([int]$Port)
    $tcp = New-Object System.Net.Sockets.TcpClient
    $tcp.NoDelay = $true
    $tcp.Connect('127.0.0.1', $Port)
    return $tcp
}

function Close-Relay {
    param($Tcp)
    if ($null -eq $Tcp) { return }
    try { $Tcp.Close() } catch { }
    try { $Tcp.Dispose() } catch { }
}

function Send-Frame {
    param($Tcp, [string]$Json)
    $payload = [System.Text.Encoding]::UTF8.GetBytes($Json)
    $len = $payload.Length
    $frame = New-Object byte[] (4 + $len)
    $frame[0] = [byte](($len -shr 24) -band 0xFF)
    $frame[1] = [byte](($len -shr 16) -band 0xFF)
    $frame[2] = [byte](($len -shr 8) -band 0xFF)
    $frame[3] = [byte]($len -band 0xFF)
    [Array]::Copy($payload, 0, $frame, 4, $len)
    $stream = $Tcp.GetStream()
    $stream.Write($frame, 0, $frame.Length)
    $stream.Flush()
}

function Read-Frame {
    param($Tcp, [int]$TimeoutMs = 4000)
    if ($null -eq $Tcp) { return $null }
    try {
        $stream = $Tcp.GetStream()
        $stream.ReadTimeout = $TimeoutMs
        $header = New-Object byte[] 4
        $got = 0
        while ($got -lt 4) {
            $n = $stream.Read($header, $got, 4 - $got)
            if ($n -le 0) { return $null }
            $got += $n
        }
        $len = ([int]$header[0] -shl 24) -bor ([int]$header[1] -shl 16) -bor ([int]$header[2] -shl 8) -bor [int]$header[3]
        $payload = New-Object byte[] $len
        $got = 0
        while ($got -lt $len) {
            $n = $stream.Read($payload, $got, $len - $got)
            if ($n -le 0) { return $null }
            $got += $n
        }
        return [System.Text.Encoding]::UTF8.GetString($payload)
    } catch {
        return $null
    }
}

function Read-JsonFrame {
    param($Tcp, [int]$TimeoutMs = 4000)
    $raw = Read-Frame -Tcp $Tcp -TimeoutMs $TimeoutMs
    if ($null -eq $raw) { return [pscustomobject]@{ Raw = $null; Json = $null } }
    $parsed = $null
    try { $parsed = $raw | ConvertFrom-Json } catch { }
    return [pscustomobject]@{ Raw = $raw; Json = $parsed }
}

function Check-RelayError {
    param([string]$Name, $Tcp, [string]$ExpectedMessage)
    $frame = Read-JsonFrame -Tcp $Tcp
    $ok = ($null -ne $frame.Json) -and ($frame.Json.type -eq 'relay_error') -and ($frame.Json.message -eq $ExpectedMessage)
    $detail = ''
    if ($null -ne $frame.Raw) { $detail = $frame.Raw }
    Check $Name $ok $detail
}

$allServer = $null
$masterServer = $null
$relayServer = $null

try {
    if (-not $NoBuild) {
        Write-Host 'Building servers/DarkSpace.Servers (Release)...'
        & dotnet build $script:Project -c Release --nologo -v q
        if ($LASTEXITCODE -ne 0) { throw "dotnet build failed with exit code $LASTEXITCODE" }
    }
    if (-not (Test-Path $script:Dll)) { throw "Server assembly not found: $script:Dll" }
    if (Test-Path $script:TempDir) { Remove-Item -Recurse -Force $script:TempDir }
    New-Item -ItemType Directory -Force -Path $script:TempDir | Out-Null

    # Server assembly version banner sanity.
    Write-Host 'Dark Space Servers external test'
    $item = Get-Item $script:Dll
    Write-Host ("  assembly: " + $item.FullName + " (" + $item.Length + " bytes, built " + $item.LastWriteTime.ToString('yyyy-MM-dd HH:mm:ss') + ")")

    # ------------------------------------------------------------------
    Section 'All mode: master HTTP + relay TCP (real process, free loopback ports)'
    $masterPort = Get-FreeTcpPort
    $relayPort = Get-FreeTcpPort
    $ttl = 3
    $allServer = Start-Server -LogName 'all' -Arguments @('--mode', 'all', '--bind', '127.0.0.1', '--master-port', "$masterPort", '--relay-port', "$relayPort", '--room-ttl-seconds', "$ttl", '--max-clients-per-room', '4', '--verbose')
    if (-not (Wait-Health -Port $masterPort)) {
        throw ("all-mode server did not become healthy on port " + $masterPort + "; err: " + (Get-Content -Raw $allServer.ErrLog -ErrorAction SilentlyContinue))
    }
    Check 'all-mode: /healthz reachable' $true
    $http = New-ApiClient -Port $masterPort

    $h = Invoke-Api $http 'GET' '/healthz'
    Check 'healthz: 200 {ok:true, rooms:0, uptimeSeconds}' (($h.Status -eq 200) -and ($h.Json.ok -eq $true) -and ($h.Json.rooms -eq 0) -and ($null -ne $h.Json.uptimeSeconds)) $h.Text

    $bad = Invoke-Api $http 'POST' '/v1/rooms' '{bad'
    Check 'POST /v1/rooms invalid JSON -> 400 invalid_json' (($bad.Status -eq 400) -and ($bad.Json.error -eq 'invalid_json')) $bad.Text

    $created = Invoke-Api $http 'POST' '/v1/rooms' '{"hostName":"Alice","roomName":"Evening Run","maxPlayers":4,"worldSeed":42,"directPort":27502,"status":"lobby"}'
    $code = $created.Json.code
    $hostToken = $created.Json.hostToken
    $relayToken = $created.Json.relayToken
    Check 'POST /v1/rooms -> 201' (($created.Status -eq 201) -and ($null -ne $code)) $created.Text
    Check 'create: code 6 chars unambiguous alphabet' ($null -ne $code -and $code -cmatch '^[ABCDEFGHJKLMNPQRSTUVWXYZ23456789]{6}$') "$code"
    Check 'create: hostToken/relayToken 32 lowercase hex and distinct' ($null -ne $hostToken -and $hostToken -cmatch '^[0-9a-f]{32}$' -and $null -ne $relayToken -and $relayToken -cmatch '^[0-9a-f]{32}$' -and $hostToken -ne $relayToken)
    Check 'create: relayHost/relayPort/expiresInSeconds' (($created.Json.relayHost -eq '127.0.0.1') -and ($created.Json.relayPort -eq $relayPort) -and ($created.Json.expiresInSeconds -eq $ttl)) $created.Text

    $created2 = Invoke-Api $http 'POST' '/v1/rooms' '{"hostName":"Second","roomName":"Second"}'
    Check 'create: second room has different code' (($created2.Status -eq 201) -and ($created2.Json.code -ne $code)) $created2.Text

    $room = Invoke-Api $http 'GET' ("/v1/rooms/" + $code)
    Check 'GET /v1/rooms/{code}: contract fields, no tokens' (($room.Status -eq 200) -and ($room.Json.code -eq $code) -and ($room.Json.roomName -eq 'Evening Run') -and ($room.Json.hostName -eq 'Alice') -and ($room.Json.players -eq 1) -and ($room.Json.maxPlayers -eq 4) -and ($room.Json.status -eq 'lobby') -and ($room.Json.worldSeed -eq 42) -and ($room.Json.relayHost -eq '127.0.0.1') -and ($room.Json.relayPort -eq $relayPort) -and ($room.Text -notmatch 'hostToken|relayToken') -and ($room.Text -notmatch [regex]::Escape($hostToken)) -and ($room.Text -notmatch [regex]::Escape($relayToken))) $room.Text

    $list = Invoke-Api $http 'GET' '/v1/rooms'
    $listed = $null
    if ($null -ne $list.Json -and $null -ne $list.Json.rooms) {
        $listed = @($list.Json.rooms | Where-Object { $_.code -eq $code })
    }
    Check 'GET /v1/rooms: lists room, no token fields/values' (($list.Status -eq 200) -and ($listed.Count -eq 1) -and ($listed[0].roomName -eq 'Evening Run') -and ($listed[0].hostName -eq 'Alice') -and ($listed[0].players -eq 1) -and ($listed[0].maxPlayers -eq 4) -and ($listed[0].status -eq 'lobby') -and ($null -ne $listed[0].createdAt) -and ($list.Text -notmatch 'hostToken|relayToken') -and ($list.Text -notmatch [regex]::Escape($hostToken))) $list.Text

    $clampHigh = Invoke-Api $http 'POST' '/v1/rooms' '{"hostName":"  Bob  ","roomName":"High","maxPlayers":99,"status":"weird"}'
    $clampHighRoom = Invoke-Api $http 'GET' ("/v1/rooms/" + $clampHigh.Json.code)
    Check 'create: maxPlayers=99 clamped to 4, invalid status -> lobby, hostName trimmed' (($clampHigh.Status -eq 201) -and ($clampHighRoom.Json.maxPlayers -eq 4) -and ($clampHighRoom.Json.status -eq 'lobby') -and ($clampHighRoom.Json.hostName -eq 'Bob')) $clampHighRoom.Text
    $clampLow = Invoke-Api $http 'POST' '/v1/rooms' '{"hostName":"Low","roomName":"Low","maxPlayers":1}'
    $clampLowRoom = Invoke-Api $http 'GET' ("/v1/rooms/" + $clampLow.Json.code)
    Check 'create: maxPlayers=1 clamped to 2' (($clampLow.Status -eq 201) -and ($clampLowRoom.Json.maxPlayers -eq 2)) $clampLowRoom.Text

    $missing = Invoke-Api $http 'GET' '/v1/rooms/ZZZZZZ'
    Check 'GET unknown room -> 404 room_not_found' (($missing.Status -eq 404) -and ($missing.Json.error -eq 'room_not_found')) $missing.Text

    $patchNoToken = Invoke-Api $http 'PATCH' ("/v1/rooms/" + $code) '{"players":2}'
    Check 'PATCH without token -> 403 invalid_token' (($patchNoToken.Status -eq 403) -and ($patchNoToken.Json.error -eq 'invalid_token')) $patchNoToken.Text
    $patchWrong = Invoke-Api $http 'PATCH' ("/v1/rooms/" + $code) '{"hostToken":"deadbeef","players":2}'
    Check 'PATCH wrong token -> 403 invalid_token' (($patchWrong.Status -eq 403) -and ($patchWrong.Json.error -eq 'invalid_token')) $patchWrong.Text
    $patchOk = Invoke-Api $http 'PATCH' ("/v1/rooms/" + $code) ('{"hostToken":"' + $hostToken + '","players":2,"status":"playing"}')
    Check 'PATCH valid -> 200 {ok:true, code, expiresInSeconds}' (($patchOk.Status -eq 200) -and ($patchOk.Json.ok -eq $true) -and ($patchOk.Json.code -eq $code) -and ($patchOk.Json.expiresInSeconds -eq $ttl)) $patchOk.Text
    $roomAfter = Invoke-Api $http 'GET' ("/v1/rooms/" + $code)
    Check 'PATCH updates players/status' (($roomAfter.Json.players -eq 2) -and ($roomAfter.Json.status -eq 'playing')) $roomAfter.Text

    # Heartbeat keeps room alive longer than TTL.
    for ($i = 0; $i -lt 3; $i++) {
        Start-Sleep -Milliseconds 1300
        $hb = Invoke-Api $http 'PATCH' ("/v1/rooms/" + $code) -HostToken $hostToken
        if ($hb.Status -ne 200) { break }
    }
    $alive = Invoke-Api $http 'GET' ("/v1/rooms/" + $code)
    Check 'heartbeat (PATCH every 1.3s for 3.9s) keeps room alive past 3s TTL' (($alive.Status -eq 200) -and ($alive.Json.code -eq $code)) $alive.Text

    $delWrong = Invoke-Api $http 'DELETE' ("/v1/rooms/" + $code) -HostToken 'wrong'
    Check 'DELETE wrong token -> 403' ($delWrong.Status -eq 403) $delWrong.Text
    $delOk = Invoke-Api $http 'DELETE' ("/v1/rooms/" + $code) -HostToken $hostToken
    Check 'DELETE X-Host-Token -> 200 {ok:true}' (($delOk.Status -eq 200) -and ($delOk.Json.ok -eq $true)) $delOk.Text
    $gone = Invoke-Api $http 'GET' ("/v1/rooms/" + $code)
    Check 'GET deleted room -> 404 room_not_found' (($gone.Status -eq 404) -and ($gone.Json.error -eq 'room_not_found')) $gone.Text

    # TTL expiry without heartbeat.
    $ttlCreated = Invoke-Api $http 'POST' '/v1/rooms' '{"hostName":"Expire","roomName":"Expire"}'
    $ttlCode = $ttlCreated.Json.code
    Start-Sleep -Milliseconds 4200
    $expired = Invoke-Api $http 'GET' ("/v1/rooms/" + $ttlCode)
    Check 'TTL: room removed after 3s without heartbeat -> 404 room_not_found' (($expired.Status -eq 404) -and ($expired.Json.error -eq 'room_not_found')) $expired.Text
    $listAfterExpire = Invoke-Api $http 'GET' '/v1/rooms'
    Check 'TTL: expired room absent from list' ($listAfterExpire.Text -notmatch [regex]::Escape($ttlCode)) $listAfterExpire.Text

    # ------------------------------------------------------------------
    Section 'Relay in all mode (same process, shared registry)'

    $r1 = Invoke-Api $http 'POST' '/v1/rooms' '{"hostName":"RelayHost","roomName":"Relay Room","maxPlayers":4}'
    $rcode = $r1.Json.code
    $rhostToken = $r1.Json.hostToken
    $rrelayToken = $r1.Json.relayToken

    $c = Connect-Relay -Port $relayPort
    Send-Frame $c ('{"type":"relay_register","room":"' + $rcode + '","token":"wrong-token"}')
    Check-RelayError 'register wrong relayToken -> relay_error invalid_token' $c 'invalid_token'
    Close-Relay $c

    $c = Connect-Relay -Port $relayPort
    Send-Frame $c ('{"type":"relay_register","room":"ZZZZZZ","token":"' + $rrelayToken + '"}')
    Check-RelayError 'register unknown room -> relay_error room_not_found' $c 'room_not_found'
    Close-Relay $c

    $hostConn = Connect-Relay -Port $relayPort
    Send-Frame $hostConn ('{"type":"relay_register","room":"' + $rcode + '","token":"' + $rrelayToken + '"}')
    $f = Read-JsonFrame $hostConn
    Check 'host relay_register -> relay_registered' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_registered') -and ($f.Json.room -eq $rcode)) $f.Raw

    $client1 = Connect-Relay -Port $relayPort
    Send-Frame $client1 ('{"type":"relay_join","room":"' + $rcode + '","name":"Bob"}')
    $f = Read-JsonFrame $client1
    Check 'client1 relay_join -> relay_joined connId=1' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_joined') -and ($f.Json.connId -eq 1) -and ($f.Json.room -eq $rcode)) $f.Raw
    $f = Read-JsonFrame $hostConn
    Check 'host gets relay_peer joined Bob connId=1' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_peer') -and ($f.Json.connId -eq 1) -and ($f.Json.event -eq 'joined') -and ($f.Json.name -eq 'Bob')) $f.Raw

    $client2 = Connect-Relay -Port $relayPort
    Send-Frame $client2 ('{"type":"relay_join","room":"' + $rcode + '","name":"Carol"}')
    $f = Read-JsonFrame $client2
    Check 'client2 relay_join -> relay_joined connId=2' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_joined') -and ($f.Json.connId -eq 2)) $f.Raw
    $f = Read-JsonFrame $hostConn
    Check 'host gets relay_peer joined Carol connId=2' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_peer') -and ($f.Json.connId -eq 2) -and ($f.Json.event -eq 'joined') -and ($f.Json.name -eq 'Carol')) $f.Raw

    $clientRaw = '{"type":"cmd","seq":1,"text":"hello"}'
    Send-Frame $client1 $clientRaw
    $f = Read-JsonFrame $hostConn
    Check 'client1 -> host relay_from_client connId=1 data==raw' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_from_client') -and ($f.Json.connId -eq 1) -and ($f.Json.data -eq $clientRaw)) $f.Raw

    $snap1 = '{"type":"snap","tick":60}'
    Send-Frame $hostConn ('{"type":"relay_to_client","connId":1,"data":' + (($snap1 | ConvertTo-Json)) + '}')
    $f = Read-JsonFrame $client1
    Check 'host relay_to_client -> client1 gets raw frame' (($null -ne $f.Raw) -and ($f.Raw -eq $snap1)) $f.Raw

    $bcast1 = '{"type":"snap","tick":61}'
    Send-Frame $hostConn ('{"type":"relay_broadcast","data":' + (($bcast1 | ConvertTo-Json)) + '}')
    $f1 = Read-JsonFrame $client1
    $f2 = Read-JsonFrame $client2
    Check 'host relay_broadcast -> client1 raw frame' (($null -ne $f1.Raw) -and ($f1.Raw -eq $bcast1)) $f1.Raw
    Check 'host relay_broadcast -> client2 raw frame (targeted frame not leaked)' (($null -ne $f2.Raw) -and ($f2.Raw -eq $bcast1)) $f2.Raw

    Close-Relay $client2
    $f = Read-JsonFrame $hostConn
    Check 'client2 disconnect -> host relay_peer left Carol connId=2' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_peer') -and ($f.Json.connId -eq 2) -and ($f.Json.event -eq 'left') -and ($f.Json.name -eq 'Carol')) $f.Raw

    $client3 = Connect-Relay -Port $relayPort
    Send-Frame $client3 ('{"type":"relay_join","room":"' + $rcode + '","name":"Dave"}')
    $f = Read-JsonFrame $client3
    Check 'next client gets connId=3 (ids not reused)' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_joined') -and ($f.Json.connId -eq 3)) $f.Raw
    $f = Read-JsonFrame $hostConn
    Check 'host gets relay_peer joined Dave connId=3' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_peer') -and ($f.Json.connId -eq 3) -and ($f.Json.event -eq 'joined')) $f.Raw

    # Malformed JSON from a joined client closes only that client.
    $rogue = Connect-Relay -Port $relayPort
    Send-Frame $rogue ('{"type":"relay_join","room":"' + $rcode + '","name":"Rogue"}')
    $f = Read-JsonFrame $rogue
    Check 'rogue client joined connId=4' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_joined') -and ($f.Json.connId -eq 4)) $f.Raw
    $f = Read-JsonFrame $hostConn
    Check 'host gets relay_peer joined Rogue connId=4' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_peer') -and ($f.Json.connId -eq 4) -and ($f.Json.event -eq 'joined')) $f.Raw
    Send-Frame $rogue 'this is not json'
    $f = Read-JsonFrame $hostConn
    Check 'malformed client frame -> host gets relay_peer left Rogue connId=4' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_peer') -and ($f.Json.connId -eq 4) -and ($f.Json.event -eq 'left') -and ($f.Json.name -eq 'Rogue')) $f.Raw
    $closed = Read-Frame -Tcp $rogue -TimeoutMs 2500
    Check 'malformed client frame -> rogue connection closed' ($null -eq $closed)
    Close-Relay $rogue

    $afterBad = '{"ok":true}'
    Send-Frame $client1 $afterBad
    $f = Read-JsonFrame $hostConn
    Check 'server alive after malformed client frame' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_from_client') -and ($f.Json.connId -eq 1) -and ($f.Json.data -eq $afterBad)) $f.Raw

    # Host disconnect closes clients.
    Close-Relay $hostConn
    $f = Read-JsonFrame $client1
    Check 'host disconnect -> client relay_error host_disconnected' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_error') -and ($f.Json.message -eq 'host_disconnected')) $f.Raw
    $f = Read-JsonFrame $client3
    Check 'host disconnect -> other client relay_error host_disconnected' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_error') -and ($f.Json.message -eq 'host_disconnected')) $f.Raw
    Close-Relay $client1
    Close-Relay $client3

    $late = Connect-Relay -Port $relayPort
    Send-Frame $late ('{"type":"relay_join","room":"' + $rcode + '","name":"Late"}')
    Check-RelayError 'join after host disconnect -> relay_error room_not_found' $late 'room_not_found'
    Close-Relay $late

    # DELETE via master closes relay room and notifies host + clients.
    $host2 = Connect-Relay -Port $relayPort
    Send-Frame $host2 ('{"type":"relay_register","room":"' + $rcode + '","token":"' + $rrelayToken + '"}')
    $f = Read-JsonFrame $host2
    Check 'room can be re-registered after host disconnect' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_registered') -and ($f.Json.room -eq $rcode)) $f.Raw
    $client7 = Connect-Relay -Port $relayPort
    Send-Frame $client7 ('{"type":"relay_join","room":"' + $rcode + '","name":"Heidi"}')
    $f = Read-JsonFrame $client7
    Check 'new relay room starts connId at 1' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_joined') -and ($f.Json.connId -eq 1)) $f.Raw
    $f = Read-JsonFrame $host2
    Check 'host2 gets relay_peer joined Heidi connId=1' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_peer') -and ($f.Json.connId -eq 1)) $f.Raw

    $delRoom = Invoke-Api $http 'DELETE' ("/v1/rooms/" + $rcode) -HostToken $rhostToken
    Check 'DELETE relay room via master -> 200' (($delRoom.Status -eq 200) -and ($delRoom.Json.ok -eq $true)) $delRoom.Text
    $f = Read-JsonFrame $client7
    Check 'DELETE room -> relay client gets relay_error room_closed' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_error') -and ($f.Json.message -eq 'room_closed')) $f.Raw
    $f = Read-JsonFrame $host2
    Check 'DELETE room -> relay host gets relay_error room_closed' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_error') -and ($f.Json.message -eq 'room_closed')) $f.Raw
    Close-Relay $client7
    Close-Relay $host2

    $http.Dispose()
    # Check the process stayed alive until we stopped it.
    Check 'all-mode process stayed alive through all tests' ($allServer.Process.HasExited -eq $false)
    Stop-Server $allServer

    # ------------------------------------------------------------------
    Section 'Separate --mode master (with --public-host)'
    $masterOnlyPort = Get-FreeTcpPort
    $masterServer = Start-Server -LogName 'master' -Arguments @('--mode', 'master', '--bind', '127.0.0.1', '--master-port', "$masterOnlyPort", '--public-host', 'play.example.com', '--room-ttl-seconds', '30')
    if (-not (Wait-Health -Port $masterOnlyPort)) { throw 'master-only server did not become healthy' }
    $mhttp = New-ApiClient -Port $masterOnlyPort
    $mh = Invoke-Api $mhttp 'GET' '/healthz'
    Check 'master-only: healthz ok' (($mh.Status -eq 200) -and ($mh.Json.ok -eq $true)) $mh.Text
    $mc = Invoke-Api $mhttp 'POST' '/v1/rooms' '{"hostName":"Vps","roomName":"Public","worldSeed":777,"directPort":27502}'
    Check 'master-only: create uses --public-host and default relay port 27501' (($mc.Status -eq 201) -and ($mc.Json.relayHost -eq 'play.example.com') -and ($mc.Json.relayPort -eq 27501) -and ($mc.Json.expiresInSeconds -eq 30)) $mc.Text
    $mg = Invoke-Api $mhttp 'GET' ("/v1/rooms/" + $mc.Json.code)
    Check 'master-only: GET room returns public relayHost/relayPort' (($mg.Status -eq 200) -and ($mg.Json.relayHost -eq 'play.example.com') -and ($mg.Json.relayPort -eq 27501)) $mg.Text
    $mhttp.Dispose()
    Check 'master-only process stayed alive through tests' ($masterServer.Process.HasExited -eq $false)
    Stop-Server $masterServer

    # ------------------------------------------------------------------
    Section 'Separate --mode relay (standalone, trusted registration)'
    $relayOnlyPort = Get-FreeTcpPort
    $relayServer = Start-Server -LogName 'relay' -Arguments @('--mode', 'relay', '--bind', '127.0.0.1', '--relay-port', "$relayOnlyPort", '--max-rooms', '2', '--max-clients-per-room', '1')
    $relayHealthy = $false
    $deadline = (Get-Date).AddSeconds(15)
    while ((Get-Date) -lt $deadline) {
        try {
            $probe = Connect-Relay -Port $relayOnlyPort
            Close-Relay $probe
            $relayHealthy = $true
            break
        } catch {
            Start-Sleep -Milliseconds 150
        }
    }
    Check 'relay-only: TCP port accepting connections' $relayHealthy
    if ($relayHealthy) {
        $rc = Connect-Relay -Port $relayOnlyPort
        Send-Frame $rc '{"type":"relay_register","room":"AAAAAA","token":"anything"}'
        $f = Read-JsonFrame $rc
        Check 'relay-only: register AAAAAA trusted -> relay_registered' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_registered') -and ($f.Json.room -eq 'AAAAAA')) $f.Raw
        $rh = $rc
        $rcl = Connect-Relay -Port $relayOnlyPort
        Send-Frame $rcl '{"type":"relay_join","room":"AAAAAA","name":"Zoe"}'
        $f = Read-JsonFrame $rcl
        Check 'relay-only: client join -> relay_joined connId=1' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_joined') -and ($f.Json.connId -eq 1)) $f.Raw
        $f = Read-JsonFrame $rh
        Check 'relay-only: host notified joined Zoe' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_peer') -and ($f.Json.event -eq 'joined') -and ($f.Json.name -eq 'Zoe')) $f.Raw
        $rframe = '{"type":"cmd","n":7}'
        Send-Frame $rcl $rframe
        $f = Read-JsonFrame $rh
        Check 'relay-only: client->host forwarding' (($null -ne $f.Json) -and ($f.Json.type -eq 'relay_from_client') -and ($f.Json.data -eq $rframe)) $f.Raw
        $rb = '{"type":"snap","n":8}'
        Send-Frame $rh ('{"type":"relay_broadcast","data":' + (($rb | ConvertTo-Json)) + '}')
        $f = Read-JsonFrame $rcl
        Check 'relay-only: host broadcast to client' (($null -ne $f.Raw) -and ($f.Raw -eq $rb)) $f.Raw
        $rcl2 = Connect-Relay -Port $relayOnlyPort
        Send-Frame $rcl2 '{"type":"relay_join","room":"AAAAAA","name":"TooMany"}'
        Check-RelayError 'relay-only: client cap 1 -> room_full' $rcl2 'room_full'
        Close-Relay $rcl2
        Close-Relay $rcl
        Close-Relay $rh
    }
    Stop-Server $relayServer
} catch {
    $script:Failed++
    Write-Host ("  [FAIL] test run crashed: " + $_.Exception.Message) -ForegroundColor Red
    Write-Host $_.ScriptStackTrace
} finally {
    Stop-Server $allServer
    Stop-Server $masterServer
    Stop-Server $relayServer
    Start-Sleep -Milliseconds 200
    foreach ($p in $script:Processes) {
        try {
            if ($p -and -not $p.HasExited) { Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue }
        } catch { }
    }
    if ($KeepLogs) {
        Write-Host ("Logs kept in: " + $script:TempDir)
    } else {
        try { if (Test-Path $script:TempDir) { Remove-Item -Recurse -Force $script:TempDir -ErrorAction SilentlyContinue } } catch { }
    }
}

if ($script:Failed -eq 0) {
    Write-Host ("SERVERS TEST PASSED: " + $script:Passed + " checks")
    exit 0
} else {
    Write-Host ("SERVERS TEST FAILED: " + $script:Passed + " passed, " + $script:Failed + " failed") -ForegroundColor Red
    exit 1
}
