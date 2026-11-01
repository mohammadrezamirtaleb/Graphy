# Contributing to Plotforge

Thank you for your interest in contributing to Plotforge! We welcome contributions from scientific developers, laboratory researchers, and software engineers worldwide.

---

## 1. Development Environment & Prerequisites
- **Operating System:** Windows 10/11 (x64 or ARM64)
- **.NET SDK:** .NET 10 LTS (`10.0.x`)
- **IDE:** Visual Studio 2026, JetBrains Rider, or VS Code with C# Dev Kit

### Building the Project
```powershell
dotnet build
dotnet test
```

---

## 2. Architecture & Layering Rules
Plotforge enforces strict architectural boundaries validated automatically by `NetArchTest` in `Pf.ArchTests`:
1. **Core / Domain Independence:**
   `Pf.Core`, `Pf.Data`, `Pf.Expr`, `Pf.Analysis`, `Pf.Plot`, `Pf.Render`, and `Pf.IO` **must never** reference WPF (`System.Windows.*`) or UI controls. Only `Pf.App` contains GUI code.
2. **Culture Safety:**
   All numeric parsing, formatting, and file exports must explicitly specify `CultureInfo.InvariantCulture`. Analyzer rules `CA1304`, `CA1305`, `CA1307`, and `CA1311` are configured as build errors.
3. **No Heavy GC Hot Paths:**
   Column storage resides in contiguous buffers (`NativeColumn<T>`); per-cell object allocations are prohibited. Hot rendering paths use `Span<T>` and SIMD vectorization.
4. **Command Pattern:**
   Every user state mutation is encapsulated in an `ICommand` supporting `Do()`, `Undo()`, and `ToScript()`.

---

## 3. Pull Request Guidelines
- **Commit Style:** Use prefix `phase-N/task-ID: summary` (e.g. `feat(analysis): add 2D gaussian peak fitting`).
- **Tests Required:** Every new feature, importer, or analysis routine must be accompanied by unit tests in `Pf.UnitTests`.
- **Zero Warnings:** Build must pass with `TreatWarningsAsErrors=true` and all analyzers enabled.
- **Documentation:** Include XML documentation comments on public APIs and update relevant user guides in `docs/user/`.
