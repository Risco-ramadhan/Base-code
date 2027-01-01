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

Write-Host "6. Verifying Purchase Requests, HRIS Core & Phase 2 Time endpoints, & Audit Trail..."
$prs = Invoke-RestMethod -Uri "$BaseUrl/api/v1/purchase-requests?page=1&pageSize=5" -Headers $headers
if (-not $prs.success) { throw "Purchase Requests query failed" }
$emps = Invoke-RestMethod -Uri "$BaseUrl/api/v1/hris/employees?page=1&pageSize=10" -Headers $headers
if (-not $emps.success -or $emps.data.counts.total -lt 3) { throw "HRIS employees query failed" }
$myEmp = Invoke-RestMethod -Uri "$BaseUrl/api/v1/hris/employees/me" -Headers $headers
if (-not $myEmp.success -or -not $myEmp.data.employeeNumber) { throw "HRIS ESS /employees/me failed" }
$orgUnits = Invoke-RestMethod -Uri "$BaseUrl/api/v1/hris/org-units" -Headers $headers
if (-not $orgUnits.success -or $orgUnits.data.Count -lt 3) { throw "HRIS org-units failed" }
$customFields = Invoke-RestMethod -Uri "$BaseUrl/api/v1/hris/custom-fields" -Headers $headers
if (-not $customFields.success) { throw "HRIS custom-fields failed" }

$today = (Get-Date).ToString("yyyy-MM-dd")
$weekAgo = (Get-Date).AddDays(-6).ToString("yyyy-MM-dd")
$shifts = Invoke-RestMethod -Uri "$BaseUrl/api/v1/hris/shifts" -Headers $headers
if (-not $shifts.success -or $shifts.data.Count -lt 4) { throw "HRIS shifts failed" }
$scheds = Invoke-RestMethod -Uri "$BaseUrl/api/v1/hris/work-schedules" -Headers $headers
if (-not $scheds.success -or $scheds.data.Count -lt 2) { throw "HRIS work-schedules failed" }
$roster = Invoke-RestMethod -Uri "$BaseUrl/api/v1/hris/roster?fromDate=$weekAgo&toDate=$today" -Headers $headers
if (-not $roster.success -or $roster.data.Count -lt 3) { throw "HRIS roster matrix failed" }
$daily = Invoke-RestMethod -Uri "$BaseUrl/api/v1/hris/attendance/daily?fromDate=$weekAgo&toDate=$today" -Headers $headers
if (-not $daily.success) { throw "HRIS attendance daily failed" }
$leaveBal = Invoke-RestMethod -Uri "$BaseUrl/api/v1/hris/leave/balances" -Headers $headers
if (-not $leaveBal.success) { throw "HRIS leave balances failed" }
$otPol = Invoke-RestMethod -Uri "$BaseUrl/api/v1/hris/overtime/policies" -Headers $headers
if (-not $otPol.success -or $otPol.data.Count -lt 2) { throw "HRIS overtime policies failed" }
$devices = Invoke-RestMethod -Uri "$BaseUrl/api/v1/hris/attendance/devices" -Headers $headers
if (-not $devices.success -or $devices.data.Count -lt 1) { throw "HRIS devices failed" }

Write-Host "6b. Verifying HRIS Phase 3 Payroll endpoints..."
$payComps = Invoke-RestMethod -Uri "$BaseUrl/api/v1/hris/payroll/components" -Headers $headers
if (-not $payComps.success -or $payComps.data.Count -lt 15) { throw "HRIS payroll components failed" }
$payRules = Invoke-RestMethod -Uri "$BaseUrl/api/v1/hris/payroll/statutory-rules" -Headers $headers
if (-not $payRules.success -or $payRules.data.Count -lt 4) { throw "HRIS statutory rules failed" }
$payPeriods = Invoke-RestMethod -Uri "$BaseUrl/api/v1/hris/payroll/periods" -Headers $headers
if (-not $payPeriods.success -or $payPeriods.data.Count -lt 1) { throw "HRIS payroll periods failed" }
$payRuns = Invoke-RestMethod -Uri "$BaseUrl/api/v1/hris/payroll/runs" -Headers $headers
if (-not $payRuns.success) { throw "HRIS payroll runs failed" }
$simBody = @{ fixedWage = 15000000; variableTaxableEarnings = 0; ptkpStatus = "K/1"; taxCalculationMethod = "GrossUp"; jkkRiskGroup = 1; isFinalTaxPeriod = $false } | ConvertTo-Json
$sim = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/v1/hris/payroll/statutory-rules/simulate-pph21" -Headers $headers -ContentType "application/json" -Body $simBody
if (-not $sim.success -or $sim.data.pph21Amount -ne $sim.data.taxAllowanceGrossUp) { throw "HRIS PPh21 Gross-Up simulator mismatch" }
$mySlips = Invoke-RestMethod -Uri "$BaseUrl/api/v1/hris/payroll/my-payslips" -Headers $headers
if (-not $mySlips.success) { throw "HRIS ESS my-payslips failed" }

Write-Host "6c. Verifying HRIS Phase 4 Wave 4.1 (Reimbursement & Loans) endpoints..."
$rmbTypes = Invoke-RestMethod -Uri "$BaseUrl/api/v1/hris/reimbursements/types" -Headers $headers
if (-not $rmbTypes.success -or $rmbTypes.data.Count -lt 3) { throw "HRIS reimbursement types failed" }
$rmbQuotas = Invoke-RestMethod -Uri "$BaseUrl/api/v1/hris/reimbursements/quotas" -Headers $headers
if (-not $rmbQuotas.success) { throw "HRIS reimbursement quotas failed" }
$loanPolicies = Invoke-RestMethod -Uri "$BaseUrl/api/v1/hris/loans/policies" -Headers $headers
if (-not $loanPolicies.success -or $loanPolicies.data.Count -lt 2) { throw "HRIS loan policies failed" }
$loanReqs = Invoke-RestMethod -Uri "$BaseUrl/api/v1/hris/loans/requests" -Headers $headers
if (-not $loanReqs.success) { throw "HRIS loan requests failed" }

$audits = Invoke-RestMethod -Uri "$BaseUrl/api/v1/audit-logs?page=1&pageSize=10" -Headers $headers
if ($audits.data.totalCount -lt 1) { throw "Audit Trail did not record login event" }

Write-Host "7. Verifying logout..."
$logout = Invoke-RestMethod -Method Post -Uri "$BaseUrl/api/v1/auth/logout" -Headers $headers
if (-not $logout.success) { throw "Logout failed" }

Write-Host "ALL SMOKE CHECKS PASSED!" -ForegroundColor Green
