function Test-ChildProcessOwnership {
    param($Parent, $Child, [hashtable]$Owned, [datetime]$InvocationStart)
    return $null -ne $Parent -and $Owned.ContainsKey($Parent.Id) -and $Parent.StartTime -eq $Owned[$Parent.Id] -and
        $null -ne $Child -and $Child.StartTime -ge $InvocationStart
}
