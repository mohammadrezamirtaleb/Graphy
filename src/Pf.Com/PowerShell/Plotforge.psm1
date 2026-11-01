# Plotforge PowerShell Automation Module
# Provides native cmdlets to automate Plotforge from PowerShell or scripts

function New-PfSession {
    [CmdletBinding()]
    param(
        [Parameter(Position=0)]
        [string]$Name = "Untitled"
    )
    [Pf.Api.PlotforgeSession]::Create($Name)
}

function Open-PfProject {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true, Position=0)]
        [string]$Path
    )
    [Pf.Api.PlotforgeSession]::Open($Path)
}

function Import-PfData {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)]
        [Pf.Api.PlotforgeSession]$Session,
        [Parameter(Mandatory=$true)]
        [string]$Path
    )
    $Session.ImportCsv($Path)
}

function New-PfGraph {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)]
        [Pf.Api.PlotforgeSession]$Session,
        [Parameter(Mandatory=$true)]
        [string]$Name
    )
    $Session.CreateGraph($Name)
}

function Export-PfGraph {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)]
        [Pf.Plot.GraphModel]$Graph,
        [Parameter(Mandatory=$true)]
        [string]$Path,
        [int]$Width = 1000,
        [int]$Height = 750
    )
    [Pf.Api.PlotforgeSession]::ExportGraphToFile($Graph, $Path, $Width, $Height)
}

function Invoke-PfScript {
    [CmdletBinding()]
    param(
        [Parameter(Mandatory=$true)]
        [Pf.Api.PlotforgeSession]$Session,
        [Parameter(Mandatory=$true)]
        [string]$Code
    )
    $engine = New-Object Pf.Scripting.ScriptEngine
    $engine.Run($Code, $Session)
}

Export-ModuleMember -Function New-PfSession, Open-PfProject, Import-PfData, New-PfGraph, Export-PfGraph, Invoke-PfScript
