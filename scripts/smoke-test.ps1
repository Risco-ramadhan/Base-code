param(
    [string]$BaseUrl = "http://localhost:5180",
    [string]$Username = "admin@materio.local",
    [string]$Password = "AdminPassword123!"
)

$ErrorActionPreference = "Stop"

Write-Host "1. Checking /health/live and /health..."
$live = Invoke-RestMethod -Uri "$BaseUrl/health/live"
if ($live.status -ne "Healthy") { throw "/health/live failed" }
$health = Invoke-RestMethod -Uri "$BaseUrl/health"
if ($health.status -ne "Healthy" -or $health.database -ne "Connected") { throw "/health DB readiness failed" }

Write-Host "2. Checking security headers & public /client-info redaction..."
$clientResp = Invoke-WebRequest -Uri "$BaseUrl/api/v1/system/client-info" -UseBasicParsing
if ($clientResp.Headers["X-Content-Type-Options"] -ne "nosniff") { throw "Missing X-Content-Type-Options header" }
if ($clientResp.Headers["X-Frame-Options"] -ne "DENY") { throw "Missing X-Frame-Options header" }
$clientJson = $clientResp.Content | ConvertFrom-Json
if ($clientJson.data.databaseProvider) { throw "Public client-info must not expose databaseProvider" }
if ($clientJson.data.activeCustomizations.Count -gt 0) { throw "Public client-info must not expose activeCustomizations" }

Write-Host "3. Logging in & verifying HttpOnly refresh cookie..."
$session = New-Object Microsoft.PowerShell.Commands.WebRequestSession
$loginBody = @{ usernameOrEmail = $Username; password = $Password } | ConvertTo-Json
$loginResp = Invoke-WebRequest -Method Post -Uri "$BaseUrl/api/v1/auth/login" -ContentType "application/json" -Body $loginBody -WebSession $session -UseBasicParsing
$loginData = ($loginResp.Content | ConvertFrom-Json).data
$token = $loginData.accessToken
if (-not $token) { throw "Login did not return accessToken" }
$headers = @{ Authorization = "Bearer $token" }
$hasRefreshCookie = ($loginResp.Headers["Set-Cookie"] -join ";") -match "eb_refresh_token=.*httponly"
if (-not $hasRefreshCookie) { throw "Missing HttpOnly eb_refresh_token cookie" }

Write-Host "4. Verifying protected /server-details exposes technical info..."
$serverDetails = Invoke-RestMethod -Uri "$BaseUrl/api/v1/system/server-details" -Headers $headers
if (-not $serverDetails.data.databaseProvider) { throw "server-details missing databaseProvider" }

Write-Host "5. Verifying token refresh via HttpOnly cookie..."
$refreshResp = Invoke-WebRequest -Method Post -Uri "$BaseUrl/api/v1/auth/refresh" -ContentType "application/json" -Body "{}" -WebSession $session -UseBasicParsing
$newToken = ($refreshResp.Content | ConvertFrom-Json).data.accessToken
if (-not $newToken) { throw "Cookie-based token refresh failed" }
$headers = @{ Authorization = "Bearer $newToken" }

Write-Host "6. Verifying Purchase Requests list & Audit Trail contains auth events..."
$prs = Invoke-RestMethod -Uri "$BaseUrl/api/v1/purchase-requests?page=1&pageSize=5" -Headers $headers
if (-not $prs.success) { throw "Purchase Requests query failed" }
$audits = Invoke-RestMethod -Uri "$BaseUrl/api/v1/audit-logs?page=1&pageSize=10" -Headers $headers
if ($audits.data.totalCount -lt 1) { throw "Audit Trail did not record login event" }

Write-Host "7. Verifying logout..."
$logout = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/v1/auth/logout" -Headers $headers
if (-not $logout.success) { throw "Logout failed" }

Write-Host "ALL SMOKE CHECKS PASSED!" -ForegroundColor Green
