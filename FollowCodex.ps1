param([ValidateSet('Enable','Disable','Status')][string]$Mode='Status')
$ErrorActionPreference='Stop'
$name='CodexQuotaMeter - Follow Codex'
$exe=Join-Path $PSScriptRoot 'CodexQuotaMeter.exe'
$account=[Security.Principal.WindowsIdentity]::GetCurrent()
$scheduler=New-Object -ComObject 'Schedule.Service'
$scheduler.Connect()
$root=$scheduler.GetFolder('\')
$task=$null
try {
    $task=$root.GetTask($name)
} catch {
    if ($_.Exception.GetBaseException().HResult -ne -2147024894) { throw }
}
if ($task) {
    # Only manage this user's task for this copy of the program.
    $current=$task.Definition
    $owner=$current.Principal.UserId
    if ($owner -notmatch '^S-1-') {
        $owner=([Security.Principal.NTAccount]::new($owner)).Translate([Security.Principal.SecurityIdentifier]).Value
    }
    if ($owner -ne $account.User.Value -or
        $current.Actions.Count -ne 1 -or $current.Actions.Item(1).Path -ne $exe -or
        $current.Actions.Item(1).Arguments -ne '--follow $(LaunchPid)') {
        throw "A different task already uses the name '$name'. No changes made."
    }
}
if ($Mode -eq 'Status') {
    if ($task) { $task | Select-Object Name,Enabled,State,LastRunTime,LastTaskResult }
    else { Write-Output 'Not installed' }
    return
}
if ($Mode -eq 'Disable') {
    if ($task) { $root.DeleteTask($name,0) }
    Write-Output 'Automatic launch disabled. Your current session is unchanged.'
    return
}
if (-not (Test-Path -LiteralPath $exe -PathType Leaf)) { throw "Missing $exe" }
if ($task) {
    if (-not $task.Enabled) { $task.Enabled=$true }
    Write-Output 'Automatic launch enabled.'
    return
}

# Interactive token, normal privileges, no stored password or resident launcher.
$definition=$scheduler.NewTask(0)
$definition.RegistrationInfo.Description='Show the Codex Quota Meter when the OpenAI.Codex desktop app starts.'
$definition.RegistrationInfo.Author=$account.Name
$definition.Principal.UserId=$account.User.Value
$definition.Principal.LogonType=3
$definition.Principal.RunLevel=0
$definition.Settings.DisallowStartIfOnBatteries=$false
$definition.Settings.StopIfGoingOnBatteries=$false
$definition.Settings.ExecutionTimeLimit='PT0S'
$definition.Settings.MultipleInstances=2
$trigger=$definition.Triggers.Create(0)
$trigger.Subscription='<QueryList><Query Id="0" Path="Microsoft-Windows-AppModel-Runtime/Admin"><Select Path="Microsoft-Windows-AppModel-Runtime/Admin">*[System[Provider[@Name="Microsoft-Windows-AppModel-Runtime"] and EventID=201] and EventData[Data[@Name="ApplicationName"]="OpenAI.Codex_2p2nqsd0c76g0!App" and Data[@Name="ImageName"]="ChatGPT.exe"]]</Select></Query></QueryList>'
$trigger.Delay='PT2S'
[void]$trigger.ValueQueries.Create('LaunchPid',"Event/EventData/Data[@Name='ProcessID']")
$action=$definition.Actions.Create(0)
$action.Path=$exe
$action.WorkingDirectory=Split-Path -Parent $exe
$action.Arguments='--follow $(LaunchPid)'
$task=$root.RegisterTaskDefinition($name,$definition,2,$account.User.Value,$null,3)
Write-Output 'Automatic launch enabled.'
