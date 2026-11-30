# Link axes with a saved expression

Use the API to define a reproducible mapping between two axes of the same graph:

```csharp
session.LinkAxesByExpression(graph.LeftAxis, graph.BottomAxis,
    "x * 1.8 + 32", "(x - 32) / 1.8");
```

The first expression maps the master value to the slave value. The optional second expression maps back. Save Project and reopen it to retain both expressions and the reference to the restored master axis. The API operation participates in undo, redo and audit logging. This update adds an API capability; a desktop expression editor is still pending.

Use lowercase `x`, decimal points, parentheses and `+ - * / % ^`. Supported one-argument functions are `sqrt`, `abs`, `sin`, `cos`, `exp`, `ln`, `log`, `log10` and `log2`. Both `ln` and `log` mean natural logarithm. Worksheet references, aggregates and arbitrary code are rejected. Expressions are limited to 4096 characters and the shared parser's 512-token limit.

Axis linking maps the two master range endpoints and orders the resulting bounds. Use monotonic mappings over the displayed interval. This does not create a nonlinear coordinate transform or verify that the supplied inverse is mathematically correct. Results must be finite; invalid endpoints are rejected before the API changes state.

Schema 6 stores expression links. Existing schemas 1 through 5 migrate automatically. Arbitrary `Func<double, double>` mappings remain usable in memory but cannot be saved. Replacing a compiled expression delegate also prevents saving that link, avoiding a mismatch between the saved formula and its actual behavior.
