param(
    [string]$TenantId = "11111111-1111-1111-1111-111111111111",
    [string]$VehicleId = "22222222-2222-2222-2222-222222222222",
    [int]$PingCount = 10,
    [string]$MqttUsername = $env:MQTT_USERNAME,
    [string]$MqttPassword = $env:MQTT_PASSWORD
)

Write-Host "Simulating $PingCount GPS pings for Vehicle $VehicleId (Tenant $TenantId)..." -ForegroundColor Cyan

$baseLat = 40.7128
$baseLon = -74.0060
$baseOdometer = 12450.0

for ($i = 0; $i -lt $PingCount; $i++) {
    $msgId = [Guid]::NewGuid().ToString()
    $ts = (Get-Date).ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ssZ")
    $lat = [Math]::Round($baseLat + ($i * 0.0015), 6)
    $lon = [Math]::Round($baseLon + ($i * 0.0010), 6)
    $odo = [Math]::Round($baseOdometer + ($i * 0.4), 2)

    $payload = @{
        messageId  = $msgId
        vehicleId  = $VehicleId
        timestamp  = $ts
        lat        = $lat
        lon        = $lon
        speedKph   = 45.2
        heading    = 45.0
        ignition   = $true
        odometerKm = $odo
    } | ConvertTo-Json -Compress

    $topic = "fleet/$TenantId/vehicle/$VehicleId/gps"
    $pubArgs = @("exec", "fleet-mosquitto", "mosquitto_pub", "-h", "localhost", "-p", "1883", "-q", "1", "-t", $topic, "-m", $payload)
    if ($MqttUsername) { $pubArgs += @("-u", $MqttUsername) }
    if ($MqttPassword) { $pubArgs += @("-P", $MqttPassword) }
    & docker @pubArgs

    Write-Host "  [$($i+1)/$PingCount] Published ping -> lat=$lat, lon=$lon, odo=$odo km"
    Start-Sleep -Milliseconds 300
}

Write-Host "`nDone! Try these endpoints in Swagger (http://localhost:5103/swagger):" -ForegroundColor Green
Write-Host "  GET /api/v1/vehicles/$VehicleId/location  (Header: Authorization: Bearer <jwt>)"
Write-Host "  GET /api/v1/vehicles/nearby?lat=40.7128&lon=-74.0060&radiusMeters=5000"
Write-Host "  GET /api/internal/vehicles/$VehicleId/distance  (Header: X-Internal-Api-Key: <INTERNAL_API_KEY>)"