# Interactive console

Open the Interactive Console panel at the bottom of the desktop window. Commands use the current project and active worksheet. Enter a formula to calculate a value at the first row.

```text
2 + 3 * 4
mean(Y)
set Y 1 7.5
set "Signal Y" 2 X * 3
undo
redo
help
version
clear
```

The first example returns 14. Set takes the exact short column name, a one-based row and a numeric expression evaluated at that row. Quote names containing spaces. Use a decimal point in every regional setting. Set accepts existing numeric double columns and finite results. A successful edit uses the shared API command stream, audit log and project dirty indicator. GUI and console undo/redo share the same history.

Enter one command per submission, up to 4096 characters. Invalid expressions, missing columns, out-of-range rows and unsupported statements display an error and preserve cell values and history. Help lists the supported commands. Clear removes the visible output and preserves the project and its history. Switching projects makes subsequent commands use the new project.
