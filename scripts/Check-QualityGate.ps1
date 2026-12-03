param([Parameter(Mandatory)][string]$Backend, [Parameter(Mandatory)][string]$Frontend)
if ($Backend -ne 'success' -or $Frontend -ne 'success') {
    Write-Error 'Every required job must succeed; failed, cancelled, skipped or unknown results fail the gate.' -ErrorAction Continue
    exit 1
}
Write-Output 'All required jobs succeeded.'
