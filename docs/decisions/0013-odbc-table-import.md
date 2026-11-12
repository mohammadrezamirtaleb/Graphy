# ADR 0013 — Import database tables through ODBC

Status: Accepted

Use Microsoft's [System.Data.Odbc](https://www.nuget.org/packages/System.Data.Odbc/10.0.15) package, licensed under MIT. The .NET 10 package adds no package dependencies. Engine-specific drivers remain installed and licensed by the user.

The importer discovers tables and views through the driver and issues a fixed SELECT with quoted identifiers. Graphy adds an undoable snapshot to the current project and keeps credentials in the connection dialog only. This approach covers engines with a compatible driver, including file-backed sources configured as a DSN or file DSN. Access database files can use the installed Access driver directly. Database backups and proprietary files require the source engine or an export. No project format change is required.
