using System;
using Pf.Core;
using Xunit;

namespace Pf.UnitTests;

public class PropertySchemaTests
{
    private static ObjectSchema CreateTwentyPropertySchema()
    {
        var schema = new ObjectSchema();

        // 1-9: Plot Style & Marker Properties
        schema.RegisterProperty(new PropertyDefinition("plot.line.width", "Line Width", typeof(double), 1.5, "Line", min: 0.1, max: 50.0));
        schema.RegisterProperty(new PropertyDefinition("plot.line.color", "Line Color", typeof(string), "#000000", "Line"));
        schema.RegisterProperty(new PropertyDefinition("plot.line.style", "Line Style", typeof(string), "Solid", "Line", enumValues: ["Solid", "Dash", "Dot", "DashDot"]));
        schema.RegisterProperty(new PropertyDefinition("plot.marker.shape", "Marker Shape", typeof(string), "Circle", "Marker", enumValues: ["Circle", "Square", "Triangle", "Diamond", "None"]));
        schema.RegisterProperty(new PropertyDefinition("plot.marker.size", "Marker Size", typeof(double), 6.0, "Marker", min: 1.0, max: 100.0));
        schema.RegisterProperty(new PropertyDefinition("plot.marker.fillColor", "Marker Fill", typeof(string), "#4682B4", "Marker"));
        schema.RegisterProperty(new PropertyDefinition("plot.marker.strokeColor", "Marker Stroke", typeof(string), "#000000", "Marker"));
        schema.RegisterProperty(new PropertyDefinition("plot.marker.strokeWidth", "Marker Stroke Width", typeof(double), 1.0, "Marker", min: 0.0, max: 10.0));
        schema.RegisterProperty(new PropertyDefinition("plot.opacity", "Opacity", typeof(double), 1.0, "General", min: 0.0, max: 1.0));

        // 10-14: Font Properties
        schema.RegisterProperty(new PropertyDefinition("font.family", "Font Family", typeof(string), "Arial", "Font"));
        schema.RegisterProperty(new PropertyDefinition("font.size", "Font Size", typeof(double), 12.0, "Font", min: 4.0, max: 144.0));
        schema.RegisterProperty(new PropertyDefinition("font.bold", "Bold", typeof(bool), false, "Font"));
        schema.RegisterProperty(new PropertyDefinition("font.italic", "Italic", typeof(bool), false, "Font"));
        schema.RegisterProperty(new PropertyDefinition("font.color", "Font Color", typeof(string), "#000000", "Font"));

        // 15-20: Axis Properties
        schema.RegisterProperty(new PropertyDefinition("axis.title", "Axis Title", typeof(string), "Wavelength (nm)", "Axis"));
        schema.RegisterProperty(new PropertyDefinition("axis.min", "Axis Minimum", typeof(double), 0.0, "Axis"));
        schema.RegisterProperty(new PropertyDefinition("axis.max", "Axis Maximum", typeof(double), 100.0, "Axis"));
        schema.RegisterProperty(new PropertyDefinition("axis.majorStep", "Major Tick Step", typeof(double), 10.0, "Axis", min: 0.001, max: 10000.0));
        schema.RegisterProperty(new PropertyDefinition("axis.minorTicks", "Minor Ticks Count", typeof(int), 4, "Axis", min: 0, max: 20));
        schema.RegisterProperty(new PropertyDefinition("axis.gridVisible", "Show Grid", typeof(bool), true, "Axis"));

        return schema;
    }

    [Fact]
    public void PropertySchema_TwentyProperties_RoundTripJsonSuccessfully()
    {
        var schema1 = CreateTwentyPropertySchema();
        Assert.Equal(20, schema1.Definitions.Count);

        // Customize some values
        schema1.SetValue("plot.line.width", 3.5);
        schema1.SetValue("plot.marker.shape", "Diamond");
        schema1.SetValue("plot.marker.size", 12.0);
        schema1.SetValue("font.bold", true);
        schema1.SetValue("axis.title", "Absorbance (a.u.)");
        schema1.SetValue("axis.minorTicks", 8);

        string json = schema1.ToJson();
        Assert.False(string.IsNullOrWhiteSpace(json));

        // Create fresh schema and deserialize
        var schema2 = CreateTwentyPropertySchema();
        schema2.FromJson(json);

        Assert.Equal(3.5, schema2.GetValue<double>("plot.line.width"));
        Assert.Equal("Diamond", schema2.GetValue<string>("plot.marker.shape"));
        Assert.Equal(12.0, schema2.GetValue<double>("plot.marker.size"));
        Assert.True(schema2.GetValue<bool>("font.bold"));
        Assert.Equal("Absorbance (a.u.)", schema2.GetValue<string>("axis.title"));
        Assert.Equal(8, schema2.GetValue<int>("axis.minorTicks"));
        // Defaults preserved
        Assert.Equal("Solid", schema2.GetValue<string>("plot.line.style"));
        Assert.True(schema2.GetValue<bool>("axis.gridVisible"));
    }

    [Fact]
    public void PropertySchema_RejectsInvalidValues_WithDescriptiveMessages()
    {
        var schema = CreateTwentyPropertySchema();

        // Test below minimum
        var exMin = Assert.Throws<ArgumentException>(() => schema.SetValue("plot.line.width", -0.5));
        Assert.Contains("less than minimum allowed", exMin.Message, StringComparison.Ordinal);

        // Test above maximum
        var exMax = Assert.Throws<ArgumentException>(() => schema.SetValue("plot.opacity", 1.8));
        Assert.Contains("greater than maximum allowed", exMax.Message, StringComparison.Ordinal);

        // Test invalid enum
        var exEnum = Assert.Throws<ArgumentException>(() => schema.SetValue("plot.marker.shape", "StarPolygon"));
        Assert.Contains("not in allowed enum options", exEnum.Message, StringComparison.Ordinal);

        // Test invalid type conversion
        var exType = Assert.Throws<ArgumentException>(() => schema.SetValue("axis.minorTicks", "not-a-number"));
        Assert.Contains("cannot be converted", exType.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void PropertySchema_ResetToDefault_AndCopyFrom_WorkCorrectly()
    {
        var source = CreateTwentyPropertySchema();
        source.SetValue("plot.line.width", 4.0);
        source.SetValue("font.bold", true);

        var target = CreateTwentyPropertySchema();
        target.CopyFrom(source);

        Assert.Equal(4.0, target.GetValue<double>("plot.line.width"));
        Assert.True(target.GetValue<bool>("font.bold"));

        target.ResetToDefault("plot.line.width");
        Assert.Equal(1.5, target.GetValue<double>("plot.line.width"));
    }
}
