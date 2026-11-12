# Data menu

The Data menu follows the requested connector/import grouping and uses the shared
borderless menus and existing gray/orange palette.

**Import From File → Text/CSV…** imports CSV, TXT, TSV and DAT snapshots through
the text importer. **Import data** in the toolbar or **Ctrl+I** opens a picker for both text files and Excel workbooks. Graphy recognizes XLSX content even when the filename has a different extension.
**Import From File → Excel Workbook…** imports all worksheets in an XLSX workbook. Each imported file gets a workbook in Project Explorer. Undo removes the workbook from the project. To import a legacy XLS file, save it as XLSX first.

Live file/cloud/web connections, multi-file connections, Clone Import,
Re-Import Directly, Re-Import, Import All Connected Data and the persistent Excel
and Text/CSV connector entries are visible but disabled with explanations. An
imported snapshot is not described as a live connection.

The footer explicitly says no recent data sources are tracked. Paths shown in the
reference image are not imported into Graphy or presented as the user's history.
Project-file history remains available separately under File → Recent Projects.


## Import a database table

Install the driver for your database and create a named data source (DSN) in Windows ODBC Data Sources. Match the driver's architecture to Graphy. SQL Server, PostgreSQL, MySQL, Oracle, SQLite and Access can use this workflow where an appropriate driver is available. Graphy also accepts a file DSN or opens MDB and ACCDB files directly with the Access driver. Other file-based sources use the database path in their DSN settings.

Choose **Data → Connect to Database → Import ODBC table**, enter the DSN and any required credentials, and choose **List tables**. Select a table or view and choose **Import table**. The import is an independent snapshot of up to 100,000 rows. Configure a database view for smaller or filtered results. Undo removes the imported workbook. Graphy does not save credentials.

Floating-point, integer, Boolean and date columns keep their types. Nulls are marked as missing. Decimal values that need exact precision are imported as text, and binary values are represented as hexadecimal.
