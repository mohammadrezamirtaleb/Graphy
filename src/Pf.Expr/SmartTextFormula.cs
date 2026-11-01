using System.Globalization;
using System.Text.Json;

namespace Pf.Expr;

/// <summary>A text example used to infer an editable extraction rule.</summary>
public sealed record TextExample(string Input, string Output);

/// <summary>Supported deterministic text operations.</summary>
public enum TextRuleKind { Trim, Upper, Lower, Before, After, Token, Slice }

/// <summary>A sandboxed text rule; token indices and substring offsets are zero-based.</summary>
public sealed record SmartTextRule(TextRuleKind Kind, string Delimiter = "", int Index = 0, int Length = 0)
{
    /// <summary>Applies this rule; missing delimiters or out-of-range tokens produce empty text.</summary>
    [System.Diagnostics.CodeAnalysis.SuppressMessage("Globalization", "CA1308:Normalize strings to uppercase", Justification = "Lower() is an explicit user-requested text transformation, not a comparison key.")]
    public string Apply(string input)
    {
        ArgumentNullException.ThrowIfNull(input);
        if (Kind is TextRuleKind.Before or TextRuleKind.After or TextRuleKind.Token && Delimiter.Length == 0)
            throw new InvalidOperationException("An extraction delimiter cannot be empty.");
        int position;
        return Kind switch
        {
            TextRuleKind.Trim => input.Trim(), TextRuleKind.Upper => input.ToUpperInvariant(), TextRuleKind.Lower => input.ToLowerInvariant(),
            TextRuleKind.Before => (position = input.IndexOf(Delimiter, StringComparison.Ordinal)) < 0 ? string.Empty : input[..position],
            TextRuleKind.After => (position = input.LastIndexOf(Delimiter, StringComparison.Ordinal)) < 0 ? string.Empty : input[(position + Delimiter.Length)..],
            TextRuleKind.Token => Token(input),
            TextRuleKind.Slice when Index >= 0 && Length >= 0 => Index >= input.Length ? string.Empty : input.Substring(Index, Math.Min(Length, input.Length - Index)),
            _ => throw new InvalidOperationException("Invalid text rule.")
        };
    }

    private string Token(string input)
    {
        var pieces = input.Split(Delimiter, StringSplitOptions.None);
        return Index >= 0 && Index < pieces.Length ? pieces[Index] : string.Empty;
    }

    /// <summary>Returns the editable expression for this rule.</summary>
    public string ToExpression() => Kind switch
    {
        TextRuleKind.Before or TextRuleKind.After => Kind.ToString().ToUpperInvariant() + "(" + JsonSerializer.Serialize(Delimiter) + ")",
        TextRuleKind.Token => string.Create(CultureInfo.InvariantCulture, $"token({JsonSerializer.Serialize(Delimiter)}, {Index})"),
        TextRuleKind.Slice => string.Create(CultureInfo.InvariantCulture, $"slice({Index}, {Length})"),
        _ => Kind.ToString().ToUpperInvariant() + "()"
    };

    /// <summary>Parses only the documented text-rule functions; arbitrary code is not supported.</summary>
    public static SmartTextRule Parse(string expression)
    {
        if (ExpressionEngine.Parse(expression) is not FunctionCallAst function) throw new ExpressionEvaluationException("Enter a text-rule function.");
        var args = function.Arguments;
        string name = function.Name.ToUpperInvariant();
        if (args.Count == 0 && name is "TRIM" or "UPPER" or "LOWER")
            return new(name == "TRIM" ? TextRuleKind.Trim : name == "UPPER" ? TextRuleKind.Upper : TextRuleKind.Lower);
        if (args.Count == 1 && args[0] is StringAst delimiter && delimiter.Value.Length > 0 && name is "BEFORE" or "AFTER")
            return new(name == "BEFORE" ? TextRuleKind.Before : TextRuleKind.After, delimiter.Value);
        if (name == "TOKEN" && args.Count == 2 && args[0] is StringAst separator && separator.Value.Length > 0)
            return new(TextRuleKind.Token, separator.Value, Integer(args[1]));
        if (name == "SLICE" && args.Count == 2) return new(TextRuleKind.Slice, Index: Integer(args[0]), Length: Integer(args[1]));
        throw new ExpressionEvaluationException("Use trim(), upper(), lower(), before(\"delimiter\"), after(\"delimiter\"), token(\"delimiter\", index), or slice(start, length).");
    }

    /// <summary>Infers the simplest rule that agrees with at least two examples, favoring delimiters over fixed offsets.</summary>
    public static SmartTextRule Infer(IReadOnlyList<TextExample> examples)
    {
        ArgumentNullException.ThrowIfNull(examples);
        if (examples.Count < 2 || examples.Any(example => example.Input == null || string.IsNullOrEmpty(example.Output)))
            throw new ArgumentException("Provide at least two nonempty output examples.", nameof(examples));
        var candidates = new List<SmartTextRule> { new(TextRuleKind.Trim), new(TextRuleKind.Upper), new(TextRuleKind.Lower) };
        foreach (char character in examples[0].Input.Where(character => !char.IsLetterOrDigit(character)).Distinct())
        {
            string delimiter = character.ToString();
            candidates.Add(new(TextRuleKind.Before, delimiter)); candidates.Add(new(TextRuleKind.After, delimiter));
            int count = examples[0].Input.Split(delimiter, StringSplitOptions.None).Length;
            for (int i = 0; i < count; i++) candidates.Add(new(TextRuleKind.Token, delimiter, i));
        }
        for (int start = 0; start < examples[0].Input.Length; start++)
            if (examples[0].Input.AsSpan(start).StartsWith(examples[0].Output, StringComparison.Ordinal))
                candidates.Add(new(TextRuleKind.Slice, Index: start, Length: examples[0].Output.Length));
        return candidates.FirstOrDefault(rule => examples.All(example => string.Equals(rule.Apply(example.Input), example.Output, StringComparison.Ordinal)))
            ?? throw new InvalidOperationException("No supported rule matches every example. Supply more consistent examples or enter a rule directly.");
    }

    private static int Integer(ExprAst ast) => ast is NumberAst value && double.IsFinite(value.Value) && value.Value >= 0 && value.Value <= int.MaxValue && value.Value == Math.Truncate(value.Value)
        ? (int)value.Value : throw new ExpressionEvaluationException("Offsets and lengths must be nonnegative integers.");
}
