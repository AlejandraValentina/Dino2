function Select-DinoItem($Root, [string]$Name, [System.Windows.Automation.ControlType]$Type) {
    $element = [System.Windows.Automation.AutomationElement]
    $conditions = [System.Windows.Automation.AndCondition]::new(
        [System.Windows.Automation.PropertyCondition]::new($element::NameProperty, $Name),
        [System.Windows.Automation.PropertyCondition]::new($element::ControlTypeProperty, $Type))
    $item = $Root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $conditions)
    if ($null -eq $item) { throw "No se encuentra el destino de navegación: $Name" }
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
}

function Select-DinoDocument($Root, [string]$Name) {
    Select-DinoItem $Root $Name ([System.Windows.Automation.ControlType]::ListItem)
}

function Select-DinoTab($Root, [string]$Name) {
    Select-DinoItem $Root $Name ([System.Windows.Automation.ControlType]::TabItem)
}
