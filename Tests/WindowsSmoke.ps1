# Exercise the published binary on a fresh Windows runner without entering a key.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$ui = [System.Windows.Automation.AutomationElement]
$scope = [System.Windows.Automation.TreeScope]
$desktop = $ui::RootElement
$process = Start-Process -FilePath "$PSScriptRoot\..\publish\AdhdFocusOverlay.exe" -PassThru

function Wait-ForControl($Parent, $Property, $Value, $SearchScope) {
    $condition = [System.Windows.Automation.PropertyCondition]::new($Property, $Value)
    for ($i = 0; $i -lt 100; $i++) {
        $element = $Parent.FindFirst($SearchScope, $condition)
        if ($null -ne $element) { return $element }
        if ($process.HasExited) { throw "FocuSee exited during startup." }
        Start-Sleep -Milliseconds 200
    }
    $processFilter = [System.Windows.Automation.PropertyCondition]::new($ui::ProcessIdProperty, $process.Id)
    foreach ($item in $desktop.FindAll($scope::Descendants, $processFilter)) {
        Write-Host $item.Current.ClassName $item.Current.AutomationId $item.Current.Name
    }
    throw "Control was not found: $Value"
}

function Invoke-Button($Parent, $Id) {
    $element = Wait-ForControl $Parent $ui::AutomationIdProperty $Id $scope::Descendants
    $element.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Test-Minimize($element) {
    $pattern = $element.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern)
    if (!$pattern.Current.CanMinimize) { throw 'Missing minimize support' }
    $pattern.SetWindowVisualState([System.Windows.Automation.WindowVisualState]::Minimized)
    Start-Sleep -Milliseconds 400
    if ($pattern.Current.WindowVisualState -ne 'Minimized') { throw 'Minimize failed' }
    $pattern.SetWindowVisualState([System.Windows.Automation.WindowVisualState]::Normal)
    Start-Sleep -Milliseconds 400
    if ($pattern.Current.WindowVisualState -ne 'Normal') { throw 'Restore failed' }
}

function Test-Dropdown($parent, $id) {
    $control = Wait-ForControl $parent $ui::AutomationIdProperty $id $scope::Descendants
    $pattern = $control.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern)
    $pattern.Expand()
    Start-Sleep -Milliseconds 200
    if ($pattern.Current.ExpandCollapseState -ne 'Expanded') { throw "Cannot open $id" }
    $pattern.Collapse()
}

try {
    $window = Wait-ForControl $desktop $ui::NameProperty 'FocuSee' $scope::Children
    if ($window.Current.ProcessId -ne $process.Id) { throw 'Unexpected window owner' }
    Test-Minimize $window
    Invoke-Button $window 'PlanTab'
    $editor = Wait-ForControl $window $ui::AutomationIdProperty 'PlanInput' $scope::Descendants
    $editor.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('Outline -> 20 min')
    $start = Wait-ForControl $window $ui::AutomationIdProperty 'PlanStart' $scope::Descendants
    if (!$start.Current.IsEnabled) { throw 'Plan did not validate' }
    Invoke-Button $window 'PlanWithAi'
    $dialog = Wait-ForControl $desktop $ui::NameProperty ('FocuSee ' + [char]183 + ' KI-Planung') $scope::Descendants
    $field = Wait-ForControl $dialog $ui::AutomationIdProperty 'Secret' $scope::Descendants
    if (!$field.Current.IsPassword) { throw 'API key input must be masked' }
    Test-Minimize $dialog
    Test-Dropdown $dialog 'ProviderPicker'
    Test-Dropdown $dialog 'Model'
    $model = Wait-ForControl $dialog $ui::AutomationIdProperty 'Model' $scope::Descendants
    if ($model.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value -notlike 'claude-*') {
        throw 'Claude should be the default'
    }
    Invoke-Button $dialog 'LocalTab'
    $local = Wait-ForControl $dialog $ui::AutomationIdProperty 'LocalModels' $scope::Descendants
    if ($local.Current.IsOffscreen) { throw 'Local model picker missing' }
    Invoke-Button $dialog 'CustomTab'
    Test-Dropdown $dialog 'FormatPicker'
    $profile = Wait-ForControl $dialog $ui::AutomationIdProperty 'ProfileName' $scope::Descendants
    $address = Wait-ForControl $dialog $ui::AutomationIdProperty 'Address' $scope::Descendants
    $profile.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('Windows test')
    $address.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('http://127.0.0.1:11434/v1')
    $model.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue('local-test')
    Invoke-Button $dialog 'Next'
    $source = Wait-ForControl $dialog $ui::AutomationIdProperty 'SourceText' $scope::Descendants
    if ($source.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).Current.Value -notlike 'Outline*') {
        throw 'Missing plan text after saving local profile'
    }
    Invoke-Button $dialog 'Back'
    Start-Sleep -Milliseconds 400
    if (!$start.Current.IsEnabled -or $start.Current.IsOffscreen) { throw 'Plan lost after cancel' }
    Write-Output 'Windows UI smoke test passed.'
} finally {
    if (!$process.HasExited) { Stop-Process -Id $process.Id }
}
