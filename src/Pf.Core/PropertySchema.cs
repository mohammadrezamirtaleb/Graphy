using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.Json;

namespace Pf.Core;

[Flags]
public enum AffectsKind
{
    None = 0,
    Redraw = 1,
    Relayout = 2
}

public class ValidationResult
{
    public bool IsValid { get; }
    public string? ErrorMessage { get; }

    private ValidationResult(bool isValid, string? errorMessage)
    {
        IsValid = isValid;
        ErrorMessage = errorMessage;
    }

    public static ValidationResult Success() => new(true, null);
    public static ValidationResult Fail(string message) => new(false, message);
}

public class PropertyDefinition
{
    public string Key { get; }
    public string Label { get; }
    public string Group { get; }
    public string Tooltip { get; }
    public Type PropertyType { get; }
    public object? DefaultValue { get; }
    public double? MinValue { get; }
    public double? MaxValue { get; }
    public IReadOnlyList<string>? EnumValues { get; }
    public AffectsKind Affects { get; }

    public PropertyDefinition(
        string key,
        string label,
        Type propertyType,
        object? defaultValue,
        string group = "General",
        string tooltip = "",
        double? min = null,
        double? max = null,
        IReadOnlyList<string>? enumValues = null,
        AffectsKind affects = AffectsKind.Redraw)
    {
        Key = key ?? throw new ArgumentNullException(nameof(key));
        Label = label ?? throw new ArgumentNullException(nameof(label));
        PropertyType = propertyType ?? throw new ArgumentNullException(nameof(propertyType));
        DefaultValue = defaultValue;
        Group = group;
        Tooltip = tooltip;
        MinValue = min;
        MaxValue = max;
        EnumValues = enumValues;
        Affects = affects;
    }

    public ValidationResult Validate(object? value)
    {
        if (value == null)
        {
            if (PropertyType.IsValueType && Nullable.GetUnderlyingType(PropertyType) == null)
            {
                return ValidationResult.Fail($"Property '{Key}' cannot be null.");
            }
            return ValidationResult.Success();
        }

        if (!PropertyType.IsAssignableFrom(value.GetType()))
        {
            try
            {
                value = Convert.ChangeType(value, PropertyType, CultureInfo.InvariantCulture);
            }
            catch (Exception ex) when (ex is InvalidCastException or FormatException or OverflowException)
            {
                return ValidationResult.Fail($"Value '{value}' cannot be converted to {PropertyType.Name} for '{Key}'.");
            }
        }

        if (value is double or float or int or long)
        {
            double num = Convert.ToDouble(value, CultureInfo.InvariantCulture);
            if (MinValue.HasValue && num < MinValue.Value)
            {
                return ValidationResult.Fail($"Value {num} is less than minimum allowed {MinValue.Value} for '{Key}'.");
            }
            if (MaxValue.HasValue && num > MaxValue.Value)
            {
                return ValidationResult.Fail($"Value {num} is greater than maximum allowed {MaxValue.Value} for '{Key}'.");
            }
        }

        if (EnumValues != null && value is string strVal)
        {
            bool found = false;
            foreach (var allowed in EnumValues)
            {
                if (string.Equals(allowed, strVal, StringComparison.OrdinalIgnoreCase))
                {
                    found = true;
                    break;
                }
            }
            if (!found)
            {
                return ValidationResult.Fail($"Value '{strVal}' is not in allowed enum options [{string.Join(", ", EnumValues)}] for '{Key}'.");
            }
        }

        return ValidationResult.Success();
    }
}

public class ObjectSchema
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly Dictionary<string, PropertyDefinition> _definitions = new(StringComparer.Ordinal);
    private readonly Dictionary<string, object?> _values = new(StringComparer.Ordinal);

    public IReadOnlyCollection<PropertyDefinition> Definitions => _definitions.Values;

    public void RegisterProperty(PropertyDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        _definitions[definition.Key] = definition;
        _values[definition.Key] = definition.DefaultValue;
    }

    public object? GetValue(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_values.TryGetValue(key, out var val))
        {
            return val;
        }
        if (_definitions.TryGetValue(key, out var def))
        {
            return def.DefaultValue;
        }
        throw new KeyNotFoundException($"Property '{key}' not found in schema.");
    }

    public T GetValue<T>(string key)
    {
        object? val = GetValue(key);
        if (val == null) return default!;
        if (val is T typed) return typed;
        return (T)Convert.ChangeType(val, typeof(T), CultureInfo.InvariantCulture);
    }

    public void SetValue(string key, object? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (!_definitions.TryGetValue(key, out var def))
        {
            throw new KeyNotFoundException($"Property '{key}' is not defined in this schema.");
        }

        var validation = def.Validate(value);
        if (!validation.IsValid)
        {
            throw new ArgumentException(validation.ErrorMessage, nameof(value));
        }

        _values[key] = value;
    }

    public void ResetToDefault(string key)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (_definitions.TryGetValue(key, out var def))
        {
            _values[key] = def.DefaultValue;
        }
    }

    public void CopyFrom(ObjectSchema source)
    {
        ArgumentNullException.ThrowIfNull(source);
        foreach (var def in _definitions.Values)
        {
            if (source._values.TryGetValue(def.Key, out var sourceVal))
            {
                SetValue(def.Key, sourceVal);
            }
        }
    }

    public string ToJson()
    {
        return JsonSerializer.Serialize(_values, JsonOptions);
    }

    public void FromJson(string json)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(json);
        var parsed = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(json);
        if (parsed == null) return;

        foreach (var (k, v) in parsed)
        {
            if (!_definitions.TryGetValue(k, out var def)) continue;

            object? val = v.ValueKind switch
            {
                JsonValueKind.String => v.GetString(),
                JsonValueKind.Number when def.PropertyType == typeof(int) => v.GetInt32(),
                JsonValueKind.Number when def.PropertyType == typeof(long) => v.GetInt64(),
                JsonValueKind.Number => v.GetDouble(),
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                JsonValueKind.Null => null,
                _ => v.ToString()
            };

            SetValue(k, val);
        }
    }
}
