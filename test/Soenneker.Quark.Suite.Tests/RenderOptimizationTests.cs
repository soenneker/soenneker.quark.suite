using AwesomeAssertions;
using Bunit;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using System.Threading;

namespace Soenneker.Quark.Suite.Tests;

public sealed class RenderOptimizationTests : BunitContext
{
    public RenderOptimizationTests()
    {
        Services.AddLogging();
        Services.AddDefaultQuarkOptionsAsScoped();
    }

    [Test]
    public async Task Empty_delivery_after_mutable_parameters_rebuilds_attributes_once()
    {
        var attrs = new Dictionary<string, object> { ["title"] = "before" };
        var cut = Render<AttributeCacheProbe>(p => p.Add(c => c.Attributes, attrs));
        attrs["title"] = "after";
        await cut.InvokeAsync(() => cut.Instance.SetParametersAsync(ParameterView.Empty));
        cut.Find("div").GetAttribute("title").Should().Be("after");
        int builds = cut.Instance.AttributeBuilds;
        await cut.InvokeAsync(() => cut.Instance.SetParametersAsync(ParameterView.Empty));
        cut.Instance.AttributeBuilds.Should().Be(builds);
    }

    [Test]
    public void Long_class_reuse_compares_the_entire_output()
    {
        string prefix = new string('a', 200);
        var first = Render<AttributeCacheProbe>(p => p.Add(c => c.VisualClass, prefix + "x"));
        var second = Render<AttributeCacheProbe>(p => p.Add(c => c.VisualClass, prefix + "y"));
        first.Instance.LastClass.Should().Be(prefix + "x");
        second.Instance.LastClass.Should().Be(prefix + "y");
        second.Render(p => p.Add(c => c.VisualClass, prefix + "z"));
        second.Instance.LastClass.Should().Be(prefix + "z");
    }

    [Test]
    public void Dynamic_presets_observe_captured_state_with_the_same_token()
    {
        CssValue<WidthBuilder> width = "w-1";
        var preset = new QuarkPresetToken("dynamic", context => context.Width = width);
        var cut = Render<Div>(p => p.Add(c => c.Preset, preset));
        width = "w-2";
        cut.Render(p => p.Add(c => c.Preset, preset));
        cut.Find("div").GetAttribute("class").Should().Contain("w-2");
    }

    [Test]
    public void Distinct_strings_with_the_same_hash_still_update_markup()
    {
        var seen = new Dictionary<int, string>();
        string first = "", second = "";
        for (int i = 0; i < 1_000_000; i++)
        {
            string value = "collision-" + i;
            if (seen.TryGetValue(value.GetHashCode(), out var previous))
            {
                first = previous; second = value; break;
            }
            seen.Add(value.GetHashCode(), value);
        }
        second.Should().NotBeEmpty();
        var cut = Render<Div>(p => p.Add(c => c.Title, first));
        cut.Render(p => p.Add(c => c.Title, second));
        cut.Find("div").GetAttribute("title").Should().Be(second);
    }

    [Test]
    public void Forwarded_child_content_keeps_identity_and_observes_captured_state_changes()
    {
        var text = "first";
        RenderFragment content = builder => builder.AddContent(0, text);
        var cut = Render<CardHeader>(p => p.Add(c => c.ChildContent, content));
        ReferenceEquals(cut.FindComponent<Div>().Instance.ChildContent, content).Should().BeTrue();
        cut.Markup.Should().Contain("first");

        text = "second";
        cut.Render(p => p.Add(c => c.ChildContent, content));
        ReferenceEquals(cut.FindComponent<Div>().Instance.ChildContent, content).Should().BeTrue();
        cut.Markup.Should().Contain("second");
        cut.Markup.Should().NotContain("first");

        RenderFragment replacement = builder => builder.AddContent(0, "replacement");
        cut.Render(p => p.Add(c => c.ChildContent, replacement));
        ReferenceEquals(cut.FindComponent<Div>().Instance.ChildContent, replacement).Should().BeTrue();
        cut.Markup.Should().Contain("replacement");
    }

    [Test]
    public void Forwarded_empty_child_content_remains_nonnull_and_reuses_its_fragment()
    {
        var cut = Render<CardHeader>();
        RenderFragment? empty = cut.FindComponent<Div>().Instance.ChildContent;
        empty.Should().NotBeNull();
        cut.Render(p => p.Add(c => c.Class, "updated"));
        ReferenceEquals(cut.FindComponent<Div>().Instance.ChildContent, empty).Should().BeTrue();
        cut.Find("div").GetAttribute("class").Should().Contain("updated");
        cut.Find("div").TextContent.Should().BeEmpty();
    }

    [Test]
    public void Explicit_styles_render_and_update()
    {
        var cut = Render<Div>(p => p.Add(c => c.Style, "width:12px"));
        cut.Find("div").GetAttribute("style").Should().Be("width:12px");
        cut.Render(p => p.Add(c => c.Style, "width:24px"));
        cut.Find("div").GetAttribute("style").Should().Be("width:24px");
        cut.Render(p => p.Add(c => c.Style, (string?)null));
        cut.Find("div").HasAttribute("style").Should().BeFalse();
    }

    [Test]
    public void Class_only_css_values_render_update_and_clear()
    {
        var cut = Render<Div>(p => p.Add(c => c.Width, Width.Token("[12px]")));
        cut.Find("div").GetAttribute("class").Should().Be("w-[12px]");
        cut.Render(p => p.Add(c => c.Width, Width.Token("[24px]")));
        cut.Find("div").GetAttribute("class").Should().Be("w-[24px]");
        cut.Find("div").HasAttribute("style").Should().BeFalse();
        cut.Render(p => p.Add(c => c.Width, default(CssValue<WidthBuilder>)));
        (cut.Find("div").GetAttribute("class") ?? "").Should().BeEmpty();
    }

    [Test]
    public void Absent_optional_cascades_do_not_require_component_wide_render_keys()
    {
        const int payload = 42;
        var cut = Render<MutableCascadeRenderProbe>(p => p.Add(c => c.Payload, payload));
        cut.Render(p => p.Add(c => c.Payload, payload));
        cut.Instance.KeyCount.Should().Be(0);
    }

    [Test]
    public void Delivered_mutable_cascades_still_observe_changes_to_the_same_instance()
    {
        var model = new RenderProbeModel { Value = 1 };
        RenderFragment content = builder =>
        {
            builder.OpenComponent<MutableCascadeRenderProbe>(0);
            builder.CloseComponent();
        };
        var cut = Render<CascadingValue<RenderProbeModel>>(p => p.Add(c => c.Value, model).Add(c => c.ChildContent, content));
        cut.Markup.Should().Contain(">1<");
        model.Value = 2;
        cut.Render(p => p.Add(c => c.Value, model).Add(c => c.ChildContent, content));
        cut.Markup.Should().Contain(">2<");
        cut.FindComponent<MutableCascadeRenderProbe>().Instance.KeyCount.Should().Be(0);
    }

    [Test]
    public async ValueTask Content_refresh_preserves_attributes_but_parameter_changes_still_invalidate_them(CancellationToken cancellationToken)
    {
        var attrs = new Dictionary<string, object> { ["data-test"] = "before" };
        var cut = Render<AttributeCacheProbe>(p => p.Add(c => c.Attributes, attrs));
        int builds = cut.Instance.AttributeBuilds;
        string classString = cut.Instance.LastClass!;
        await cut.InvokeAsync(() => cut.Instance.SetContent("updated"));
        cut.Instance.AttributeBuilds.Should().Be(builds);
        cut.Markup.Should().Contain("updated");
        attrs["data-test"] = "after";
        cut.Render(p => p.Add(c => c.Attributes, attrs));
        cut.Find("div").GetAttribute("data-test").Should().Be("after");
        ReferenceEquals(classString, cut.Instance.LastClass).Should().BeTrue();
        cut.Render(p => p.Add(c => c.VisualClass, "changed"));
        cut.Find("div").GetAttribute("class").Should().Be("changed");
        attrs.Remove("data-test");
        cut.Render(p => p.Add(c => c.Attributes, attrs));
        cut.Find("div").HasAttribute("data-test").Should().BeFalse();
    }

    [Test]
    public void Default_suppression_renders_when_an_untracked_parameter_reference_changes()
    {
        var model = new RenderProbeModel { Value = 1 };
        var cut = Render<MutableParameterProbe>(parameters => parameters.Add(component => component.Model, model));

        cut.Render(parameters => parameters.Add(component => component.Model, new RenderProbeModel { Value = 2 }));

        cut.Markup.Should().Contain(">2<");
    }

    [Test]
    public void AlwaysRender_observes_in_place_parameter_mutation()
    {
        Services.AddSingleton(new QuarkOptions { AlwaysRender = true });
        var model = new RenderProbeModel { Value = 1 };
        var cut = Render<MutableParameterProbe>(parameters => parameters.Add(component => component.Model, model));

        model.Value = 2;
        cut.Render(parameters => parameters.Add(component => component.Model, model));

        cut.Markup.Should().Contain(">2<");
    }

    [Test]
    public void Switching_render_suppression_back_on_rebuilds_after_mutation()
    {
        var options = new QuarkOptions();
        Services.AddSingleton(options);
        var attributes = new Dictionary<string, object> { ["data-test"] = "first" };
        var cut = Render<Div>(parameters => parameters.Add(component => component.Attributes, attributes));
        options.AlwaysRender = true;
        attributes["data-test"] = "second";
        cut.Render(parameters => parameters.Add(component => component.Attributes, attributes));
        cut.Find("div").GetAttribute("data-test").Should().Be("second");
        options.AlwaysRender = false;
        attributes["data-test"] = "third";
        cut.Render(parameters => parameters.Add(component => component.Attributes, attributes));
        cut.Find("div").GetAttribute("data-test").Should().Be("third");
    }

    [Test]
    public void Literal_class_prefix_matches_builder_and_reuses_literal_without_existing_class()
    {
        var probe = new LiteralClassProbe();
        object?[] existingValues = [null, "", "  ", "caller", " caller ", 123];
        foreach (object? existing in existingValues)
        {
            probe.Build(existing, true).Should().Be(probe.Build(existing, false));
        }

        ReferenceEquals(probe.Build(null, true), LiteralClassProbe.Classes).Should().BeTrue();
    }

    [Test]
    public async ValueTask Default_rendering_observes_internal_event_state_after_parent_rerender(CancellationToken cancellationToken)
    {
        var cut = Render<InteractiveRenderProbe>(parameters => parameters.Add(component => component.Label, "Count"));

        cut.Render(parameters => parameters.Add(component => component.Label, "Count"));
        await cut.Find("button").ClickAsync(new MouseEventArgs());

        cut.Markup.Should().Contain("Count: 1");
    }

    [Test]
    public void Mutable_parameters_render_without_relying_on_a_lossy_hash()
    {
        RenderCountingProbe.RenderCount = 0;
        var model = new RenderProbeModel { Value = 1 };
        var cut = Render<RenderCountingProbe>(parameters => parameters.Add(component => component.Model, model));

        cut.Render(parameters => parameters.Add(component => component.Model, model));

        RenderCountingProbe.RenderCount.Should().Be(2);
    }

    [Test]
    public void Default_parameters_are_applied_once_per_render_generation()
    {
        DefaultApplicationProbe.ApplicationCount = 0;
        var cut = Render<DefaultApplicationProbe>(parameters => parameters.Add(component => component.Value, 1));

        DefaultApplicationProbe.ApplicationCount.Should().Be(1);

        cut.Render(parameters => parameters.Add(component => component.Value, 2));

        DefaultApplicationProbe.ApplicationCount.Should().Be(2);
    }

    [Test]
    public void Immutable_cascading_parameters_use_the_unchanged_fast_path()
    {
        CascadeKeyProbe.KeyCount = 0;
        var payload = new RenderProbeModel { Value = 1 };
        var cut = Render<CascadeProbeHost>(parameters => parameters
            .Add(component => component.Payload, payload)
            .Add(component => component.Tick, 0));

        var initialKeyCount = CascadeKeyProbe.KeyCount;
        cut.Render(parameters => parameters
            .Add(component => component.Payload, payload)
            .Add(component => component.Tick, 1));

        CascadeKeyProbe.KeyCount.Should().Be(initialKeyCount);
    }
}

public sealed class MutableCascadeRenderProbe : Element
{
    [Parameter] public int Payload { get; set; }
    [CascadingParameter] public RenderProbeModel? Cascade { get; set; }
    public int KeyCount { get; private set; }

    protected override void ComputeRenderKeyCore(ref HashCode hashCode)
    {
        base.ComputeRenderKeyCore(ref hashCode);
        KeyCount++;
        hashCode.Add(Cascade?.Value);
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "span");
        builder.AddContent(1, Cascade?.Value);
        builder.CloseElement();
    }
}

public sealed class LiteralClassProbe : RenderComponent
{
    public const string Classes = "flex items-center gap-2";

    public object Build(object? existing, bool literal)
    {
        var attrs = new Dictionary<string, object>();
        if (existing is not null)
            attrs["class"] = existing;
        if (literal)
            PrependClassAttribute(attrs, Classes);
        else
            BuildClassAttribute(attrs, static (ref Utils.PooledStringBuilders.PooledStringBuilder cls) =>
                AppendClass(ref cls, Classes));
        return attrs["class"];
    }
}

public sealed class RenderProbeModel
{
    public int Value { get; set; }
}

public sealed class MutableParameterProbe : Element
{
    [Parameter, EditorRequired]
    public RenderProbeModel Model { get; set; } = null!;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "span");
        builder.AddContent(1, Model.Value);
        builder.CloseElement();
    }
}

public sealed class InteractiveRenderProbe : Element
{
    private int _count;

    [Parameter]
    public string Label { get; set; } = "Count";

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "button");
        builder.AddAttribute(1, "onclick", EventCallback.Factory.Create<MouseEventArgs>(this, () => _count++));
        builder.AddContent(2, $"{Label}: {_count}");
        builder.CloseElement();
    }
}

public sealed class RenderCountingProbe : Element
{
    public static int RenderCount { get; set; }

    [Parameter, EditorRequired]
    public RenderProbeModel Model { get; set; } = null!;

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        RenderCount++;
        builder.OpenElement(0, "span");
        builder.AddContent(1, Model.Value);
        builder.CloseElement();
    }

    protected override void ComputeRenderKeyCore(ref HashCode hashCode)
    {
        base.ComputeRenderKeyCore(ref hashCode);
        hashCode.Add(Model);
    }
}

public sealed class DefaultApplicationProbe : Element
{
    public static int ApplicationCount { get; set; }

    [Parameter]
    public int Value { get; set; }

    protected override void ApplyDefaultParameters()
    {
        base.ApplyDefaultParameters();
        ApplicationCount++;
        DataSlot ??= "default-application-probe";
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "span");
        builder.AddMultipleAttributes(1, BuildAttributes());
        builder.AddContent(2, Value);
        builder.CloseElement();
    }
}

public sealed class CascadeProbeHost : ComponentBase
{
    [Parameter]
    public RenderProbeModel Payload { get; set; } = null!;

    [Parameter]
    public int Tick { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenComponent<CascadingValue<int>>(0);
        builder.AddAttribute(1, nameof(CascadingValue<int>.Value), 42);
        builder.AddAttribute(2, nameof(CascadingValue<int>.ChildContent), (RenderFragment)(contentBuilder =>
        {
            contentBuilder.OpenComponent<CascadeKeyProbe>(0);
            contentBuilder.AddAttribute(1, nameof(CascadeKeyProbe.Payload), Payload.Value);
            contentBuilder.CloseComponent();
        }));
        builder.CloseComponent();
        builder.AddContent(3, Tick);
    }
}

public sealed class CascadeKeyProbe : Element
{
    public static int KeyCount { get; set; }

    [CascadingParameter]
    public int CascadeValue { get; set; }

    [Parameter]
    public int Payload { get; set; }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "span");
        builder.AddContent(1, CascadeValue + Payload);
        builder.CloseElement();
    }

    protected override void ComputeRenderKeyCore(ref HashCode hashCode)
    {
        KeyCount++;
        base.ComputeRenderKeyCore(ref hashCode);
        hashCode.Add(CascadeValue);
        hashCode.Add(Payload);
    }
}

public sealed class AttributeCacheProbe : RenderComponent
{
    [Parameter] public string VisualClass { get; set; } = "initial";
    public int AttributeBuilds { get; private set; }
    public string? LastClass { get; private set; }
    private string _content = "initial";
    protected override bool AlwaysRender => false;
    public void SetContent(string content)
    {
        _content = content;
        RequestContentRender();
    }
    protected override void BuildOwnedClassAndStyle(ref Utils.PooledStringBuilders.PooledStringBuilder style,
        ref Utils.PooledStringBuilders.PooledStringBuilder classes) => AppendClass(ref classes, VisualClass);
    protected override void BuildAttributesCore(Dictionary<string, object> attrs)
    {
        AttributeBuilds++;
        LastClass = (string)attrs["class"];
    }
    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        builder.OpenElement(0, "div");
        builder.AddMultipleAttributes(1, BuildAttributes());
        builder.AddContent(2, _content);
        builder.CloseElement();
    }
}
