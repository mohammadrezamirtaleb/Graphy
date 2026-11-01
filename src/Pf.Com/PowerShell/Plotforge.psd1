@{
    RootModule = 'Plotforge.psm1'
    ModuleVersion = '0.1.0'
    GUID = '9e4a3b2c-1d0e-4f5a-6b7c-8d9e0f1a2b3c'
    Author = 'Plotforge Contributors'
    CompanyName = 'Plotforge Project'
    Copyright = 'Copyright (c) 2026 Plotforge Contributors'
    Description = 'PowerShell automation cmdlets for Plotforge scientific graphing and data analysis platform.'
    PowerShellVersion = '7.0'
    FunctionsToExport = @('New-PfSession', 'Open-PfProject', 'Import-PfData', 'New-PfGraph', 'Export-PfGraph', 'Invoke-PfScript')
    CmdletsToExport = @()
    VariablesToExport = @()
    AliasesToExport = @()
}
