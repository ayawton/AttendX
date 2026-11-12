$ErrorActionPreference = 'Stop'

$repo = (Resolve-Path (Join-Path $PSScriptRoot '..\..')).Path
$base = if ($env:BASE_URL) { $env:BASE_URL.TrimEnd('/') } else { 'http://127.0.0.1:5199' }
$sqlServer = if ($env:SQL_SERVER) { $env:SQL_SERVER } else { '(localdb)\AttendXLocalDB' }
$sqlDb = if ($env:SQL_DB) { $env:SQL_DB } else { 'attendx_db' }
$outFile = Join-Path $env:TEMP 'attendx-smoke.out'
$errFile = Join-Path $env:TEMP 'attendx-smoke.err'

$pass = New-Object System.Collections.Generic.List[string]
$fail = New-Object System.Collections.Generic.List[string]
$appProcess = $null
$startTime = $null
$adminId = $null
$foreignEventId = $null

function Add-Result([bool]$ok, [string]$message) {
    if ($ok) { $pass.Add($message) } else { $fail.Add($message) }
}

function Step([string]$message) {
    Write-Output "STEP: $message"
}

function Invoke-Sql([string]$query) {
    $result = & sqlcmd -S $sqlServer -d $sqlDb -h -1 -W -Q "SET NOCOUNT ON; $query" 2>&1
    if ($LASTEXITCODE -ne 0) { throw "sqlcmd failed: $result" }
    return ($result | Out-String).Trim()
}

function Get-Token([string]$html) {
    $match = [regex]::Match($html, 'name="__RequestVerificationToken" type="hidden" value="([^"]+)"')
    return $match.Groups[1].Value
}

function New-WebSession() {
    return New-Object Microsoft.PowerShell.Commands.WebRequestSession
}

function Invoke-Page([Microsoft.PowerShell.Commands.WebRequestSession]$session, [string]$path) {
    return Invoke-WebRequest -Uri ($base + $path) -WebSession $session -UseBasicParsing -TimeoutSec 30
}

function Invoke-Post([Microsoft.PowerShell.Commands.WebRequestSession]$session, [string]$path, [hashtable]$body) {
    return Invoke-WebRequest -Uri ($base + $path) -Method Post -WebSession $session -Body $body -UseBasicParsing -TimeoutSec 30 -MaximumRedirection 10
}

function Login([string]$userId, [string]$password) {
    $session = New-WebSession
    $loginPage = Invoke-Page $session '/Account/Login'
    $token = Get-Token $loginPage.Content
    if ([string]::IsNullOrWhiteSpace($token)) { throw "Login page had no anti-forgery token." }

    $response = Invoke-Post $session '/Account/Login' @{
        UserId = $userId
        Password = $password
        RememberMe = 'false'
        __RequestVerificationToken = $token
    }

    return @{
        Session = $session
        Response = $response
        FinalPath = $response.BaseResponse.ResponseUri.AbsolutePath
        Content = $response.Content
    }
}

try {
    Remove-Item $outFile, $errFile -ErrorAction SilentlyContinue

    # Start the app on a dedicated smoke-test port.
    $env:ASPNETCORE_URLS = $base
    $appProcess = Start-Process dotnet -ArgumentList @(
        'run',
        '--project', (Join-Path $repo 'ASI.Basecode.WebApp\ASI.Basecode.WebApp.csproj'),
        '--no-build',
        '--no-launch-profile'
    ) -WorkingDirectory $repo -PassThru -WindowStyle Hidden -RedirectStandardOutput $outFile -RedirectStandardError $errFile

    $ready = $false
    for ($i = 0; $i -lt 45; $i++) {
        Start-Sleep -Seconds 1
        try {
            $probe = Invoke-WebRequest -Uri ($base + '/Account/Login') -UseBasicParsing -TimeoutSec 3
            if ($probe.StatusCode -eq 200) { $ready = $true; break }
        } catch { }
    }
    if (-not $ready) {
        throw "App did not start on $base.`nSTDOUT:`n$(Get-Content $outFile -Tail 40 -ErrorAction SilentlyContinue | Out-String)`nSTDERR:`n$(Get-Content $errFile -Tail 40 -ErrorAction SilentlyContinue | Out-String)"
    }
    Add-Result $true 'Application started and login page loaded'
    Step 'Creating smoke fixtures'

    # Clean any leftovers from a previous smoke run before creating test fixtures.
    $startTime = Invoke-Sql "SELECT CONVERT(varchar(33), SYSDATETIME(), 126);"
    Invoke-Sql @"
DECLARE @admin int = (SELECT id FROM users WHERE student_number = 'ADMIN-SMOKE');
IF @admin IS NOT NULL
BEGIN
    DELETE FROM activity_logs WHERE created_by = @admin;
    DELETE FROM users WHERE id = @admin;
END
DECLARE @aid int = (SELECT id FROM attendances WHERE registration_id = 1001);
IF @aid IS NOT NULL
BEGIN
    DELETE FROM attendance_modification_logs WHERE attendance_id = @aid;
    DELETE FROM activity_logs WHERE module = 'Attendance' AND record_id = @aid;
    DELETE FROM attendances WHERE id = @aid;
END
DELETE FROM events WHERE title = 'Smoke Foreign Event';
"@ | Out-Null

    $adminId = Invoke-Sql "INSERT INTO users (user_id, student_number, first_name, last_name, email, password_hash, status, created_time, updated_time) VALUES ('Admin', 'ADMIN-SMOKE', 'Smoke', 'Admin', 'smoke.admin@attendx.test', 'cfbzqSaSYr14cybYqE08uw==', 'Active', SYSDATETIME(), SYSDATETIME()); SELECT CAST(SCOPE_IDENTITY() AS int);"
    $foreignEventId = Invoke-Sql "INSERT INTO events (organization_id, title, description, venue, start_time, end_time, registration_deadline, capacity, event_qr_code, status, allow_waitlist, created_time, updated_time) VALUES (1, 'Smoke Foreign Event', 'Cross-organization smoke test event', 'Smoke Hall', DATEADD(day, 1, SYSDATETIME()), DATEADD(hour, 2, DATEADD(day, 1, SYSDATETIME())), SYSDATETIME(), 10, 'EVT-1-SMOKE000001', 'Registration Open', 0, SYSDATETIME(), SYSDATETIME()); SELECT CAST(SCOPE_IDENTITY() AS int);"
    Add-Result ($null -ne $adminId -and $adminId -ne '') 'Temporary smoke-test admin created'
    Add-Result ($null -ne $foreignEventId -and $foreignEventId -ne '') 'Temporary cross-organization event created'

    # Anonymous access must land on the login page, not organizer/admin content.
    Step 'Checking anonymous redirects'
    foreach ($path in @('/Organizer/Index', '/Admin/Logs', '/Student/Index')) {
        $anonymous = New-WebSession
        try {
            $response = Invoke-Page $anonymous $path
            Add-Result ($response.Content -match 'name="Password"' -and $response.Content -match 'Student ID / Organization ID') "Anonymous $path redirects to sign-in"
        } catch {
            Add-Result $false "Anonymous $path failed: $($_.Exception.Message)"
        }
    }

    # Organizer workspace.
    Step 'Organizer login'
    try {
        $organizer = Login 'ORG-BSCS-1004' 'Al-4223680!'
        Add-Result ($organizer.FinalPath -like '/Organizer*') 'Organization account signs in to the organizer workspace'
    } catch {
        Add-Result $false "Organizer login failed: $($_.Exception.Message)"
        throw
    }

    $organizerPages = @(
        '/Organizer/Index',
        '/Organizer/Participants?id=1001',
        '/Organizer/History',
        '/Organizer/Staff',
        '/Organizer/Members',
        '/Organizer/Organization',
        '/Organizer/EventQr?id=1001',
        '/Organizer/ScanPass?id=1001',
        '/Organizer/ManageEvent?id=1001',
        '/Organizer/Reports?id=1001'
    )
    foreach ($path in $organizerPages) {
        Step "Organizer page $path"
        try {
            $response = Invoke-Page $organizer.Session $path
            Add-Result ($response.StatusCode -eq 200 -and $response.Content.Length -gt 500) "Organizer page loads: $path"
        } catch {
            Add-Result $false "Organizer page failed: $path ($($_.Exception.Message))"
        }
    }

    # First manual attendance record.
    Step 'Recording manual attendance'
    try {
    $participants = Invoke-Page $organizer.Session '/Organizer/Participants?id=1001'
    $token = Get-Token $participants.Content
    Add-Result (-not [string]::IsNullOrWhiteSpace($token)) 'Participants page exposes an anti-forgery token'
    $firstPost = Invoke-Post $organizer.Session '/Organizer/RecordParticipantAttendance' @{
        eventId = '1001'
        registrationId = '1001'
        attendanceStatus = 'Late'
        notes = 'Smoke test first record'
        reason = 'Smoke test initial record'
        __RequestVerificationToken = $token
    }
    Add-Result ($firstPost.Content -match 'Attendance status updated') 'First manual attendance saves successfully'
    } catch {
        Add-Result $false "First manual attendance failed: $($_.Exception.Message)"
        throw
    }
    Step 'Changing manual attendance'

    $attendanceId = Invoke-Sql "SELECT CAST(id AS varchar(20)) FROM attendances WHERE registration_id = 1001;"
    $firstLog = Invoke-Sql "SELECT CONCAT(previous_status, '|', new_status, '|', reason, '|', ISNULL(CAST(created_by AS varchar(20)), 'NULL')) FROM attendance_modification_logs WHERE attendance_id = $attendanceId ORDER BY id;"
    Add-Result ($firstLog -eq 'None|Late|Smoke test initial record|NULL') 'First manual record creates a modification log row with None -> Late'

    # Change the recorded status with a reason.
    $participants2 = Invoke-Page $organizer.Session '/Organizer/Participants?id=1001'
    $token2 = Get-Token $participants2.Content
    $secondPost = Invoke-Post $organizer.Session '/Organizer/RecordParticipantAttendance' @{
        eventId = '1001'
        registrationId = '1001'
        attendanceStatus = 'Excused'
        notes = 'Smoke test updated notes'
        reason = 'Smoke test status change'
        __RequestVerificationToken = $token2
    }
    Add-Result ($secondPost.Content -match 'Attendance status updated') 'Attendance status change saves successfully'

    $allLogs = Invoke-Sql "SELECT CONCAT(previous_status, '|', new_status, '|', reason) FROM attendance_modification_logs WHERE attendance_id = $attendanceId ORDER BY id;"
    Add-Result ($allLogs -match 'Late\|Excused\|Smoke test status change') 'Status change appends Late -> Excused with the reason'

    # A status change without a reason must be rejected and must not append history.
    $participants3 = Invoke-Page $organizer.Session '/Organizer/Participants?id=1001'
    $token3 = Get-Token $participants3.Content
    $thirdPost = Invoke-Post $organizer.Session '/Organizer/RecordParticipantAttendance' @{
        eventId = '1001'
        registrationId = '1001'
        attendanceStatus = 'Present'
        notes = ''
        reason = ''
        __RequestVerificationToken = $token3
    }
    Add-Result ($thirdPost.Content -match 'A reason is required') 'Status change without a reason shows a validation message'

    $currentStatus = Invoke-Sql "SELECT status FROM attendances WHERE id = $attendanceId;"
    $logCount = Invoke-Sql "SELECT CAST(COUNT(*) AS varchar(20)) FROM attendance_modification_logs WHERE attendance_id = $attendanceId;"
    Add-Result ($currentStatus -eq 'Excused' -and $logCount -eq '2') 'Rejected reason-less change leaves status and history unchanged'

    $participants4 = Invoke-Page $organizer.Session '/Organizer/Participants?id=1001'
    Add-Result ($participants4.Content -match 'Smoke test status change') 'Participant history renders the modification reason'

    # Cross-organization isolation. This signs the organizer out by design.
    Step 'Cross-organization access check'
    try {
        $crossOrg = Invoke-Page $organizer.Session ("/Organizer/Participants?id=" + $foreignEventId)
        Add-Result ($crossOrg.FinalPath -like '/Account/Login*' -or $crossOrg.Content -match 'name="Password"') 'Cross-organization event access is blocked and signs out'
    } catch {
        Add-Result $false "Cross-organization check failed: $($_.Exception.Message)"
    }

    # Admin workspace.
    Step 'Admin login'
    try {
        $admin = Login 'ADMIN-SMOKE' 'Al-4223680!'
        Add-Result ($admin.FinalPath -like '/Admin*') 'Temporary admin signs in to the admin workspace'
    } catch {
        Add-Result $false "Admin login failed: $($_.Exception.Message)"
        throw
    }

    foreach ($path in @('/Admin/Dashboard', '/Admin/Users', '/Admin/Organization', '/Admin/Events', '/Admin/Logs')) {
        Step "Admin page $path"
        try {
            $response = Invoke-Page $admin.Session $path
            Add-Result ($response.StatusCode -eq 200 -and $response.Content.Length -gt 500) "Admin page loads: $path"
        } catch {
            Add-Result $false "Admin page failed: $path ($($_.Exception.Message))"
        }
    }

    Step 'Admin activity log'
    $logsPage = Invoke-Page $admin.Session '/Admin/Logs?module=Attendance'
    Add-Result ($logsPage.Content -match 'Smoke test status change' -and $logsPage.Content -match 'Attendance') 'Admin Activity Log shows the attendance audit entry'

    $csv = Invoke-Page $admin.Session '/Admin/Logs/Export?module=Attendance'
    Add-Result ($csv.Content -match 'When,Module,Action' -and $csv.Content -match 'Smoke test status change') 'Admin Activity Log CSV export includes the audit entry'

    # Student workspace.
    Step 'Student login'
    try {
        $student = Login '18972141' 'Al-4223680!'
        Add-Result ($student.FinalPath -like '/Student*') 'Student signs in to the student workspace'
    } catch {
        Add-Result $false "Student login failed: $($_.Exception.Message)"
        throw
    }

    foreach ($path in @('/Student/Index', '/Events/Index', '/Registrations/Index', '/Notifications/Index', '/Profile/Index')) {
        Step "Student page $path"
        try {
            $response = Invoke-Page $student.Session $path
            Add-Result ($response.StatusCode -eq 200 -and $response.Content.Length -gt 500) "Student page loads: $path"
        } catch {
            Add-Result $false "Student page failed: $path ($($_.Exception.Message))"
        }
    }

    Step 'Student -> organizer access check'
    try {
        $studentOrganizer = Invoke-Page $student.Session '/Organizer/Index'
        Add-Result ($studentOrganizer.Content -notmatch 'Organization workspace' -and $studentOrganizer.Content -notmatch 'Scan student pass') 'Student cannot open the organizer workspace'
    } catch {
        Add-Result $false "Student -> organizer check failed: $($_.Exception.Message)"
    }

    Step 'Student -> admin access check'
    try {
        $studentAdmin = Invoke-Page $student.Session '/Admin/Logs'
        Add-Result ($studentAdmin.Content -notmatch 'Activity log' -or $studentAdmin.Content -match 'name="Password"') 'Student cannot open the admin activity log'
    } catch {
        Add-Result $false "Student -> admin check failed: $($_.Exception.Message)"
    }

    Write-Output '=== SMOKE PASS ==='
    $pass | ForEach-Object { Write-Output "PASS: $_" }
    if ($fail.Count -gt 0) {
        Write-Output '=== SMOKE FAIL ==='
        $fail | ForEach-Object { Write-Output "FAIL: $_" }
        exit 1
    }
    Write-Output "SMOKE SUMMARY: $($pass.Count) passed, 0 failed"
}
catch {
    Write-Output "SMOKE EXCEPTION: $($_.Exception.Message)"
    if (Test-Path $outFile) { Write-Output '--- app stdout ---'; Get-Content $outFile -Tail 30 }
    if (Test-Path $errFile) { Write-Output '--- app stderr ---'; Get-Content $errFile -Tail 30 }
    exit 1
}
finally {
    # Clean up smoke fixtures and audit rows created by this run.
    try {
        if ($startTime) {
            Invoke-Sql @"
DECLARE @admin int = (SELECT id FROM users WHERE student_number = 'ADMIN-SMOKE');
DECLARE @aid int = (SELECT id FROM attendances WHERE registration_id = 1001);
IF @aid IS NOT NULL
BEGIN
    DELETE FROM attendance_modification_logs WHERE attendance_id = @aid;
    DELETE FROM activity_logs WHERE module = 'Attendance' AND record_id = @aid;
    DELETE FROM attendances WHERE id = @aid;
END
DELETE FROM events WHERE title = 'Smoke Foreign Event';
IF @admin IS NOT NULL
BEGIN
    DELETE FROM activity_logs WHERE created_by = @admin;
    DELETE FROM users WHERE id = @admin;
END
DELETE FROM activity_logs WHERE created_time >= CONVERT(datetime2(7), '$startTime', 126)
    AND (details LIKE '%Smoke test%' OR module = 'Security');
"@ | Out-Null
        }
    } catch {
        Write-Output "CLEANUP WARNING: $($_.Exception.Message)"
    }

    if ($appProcess -and -not $appProcess.HasExited) {
        Stop-Process -Id $appProcess.Id -Force -ErrorAction SilentlyContinue
    }
    Get-NetTCPConnection -LocalPort 5199 -State Listen -ErrorAction SilentlyContinue |
        Select-Object -ExpandProperty OwningProcess -Unique |
        ForEach-Object { Stop-Process -Id $_ -Force -ErrorAction SilentlyContinue }
}
