using System.Threading.Tasks;
using AwesomeAssertions;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Soenneker.Bradix;

namespace Soenneker.Quark.Suite.Tests;

public sealed class ComponentBatchTests : BunitContext
{
    public ComponentBatchTests()
    {
        Services.AddLogging();
        Services.AddBradixSuiteAsScoped();
        Services.AddDefaultQuarkOptionsAsScoped();
        Services.AddScoped<IInputInterop, InputSelectionTestInterop>();
        JSInterop.Mode = JSRuntimeMode.Loose;
        JSInterop.SetupModule("./_content/Soenneker.Bradix.Suite/js/bradix.js").Mode = JSRuntimeMode.Loose;
    }

    [Test]
    public async Task Checkbox_cards_update_the_uncontrolled_selection()
    {
        var cut = Render<CheckboxCards>(p => p.Add(c => c.Name, "features")
            .AddChildContent<CheckboxCardsItem>(i => i.Add(c => c.Value, "chat").AddChildContent("Chat")));
        await cut.Find("input[name=features]").ChangeAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = true });
        cut.Find("label").GetAttribute("data-state").Should().Be("checked");
    }

    [Test]
    public void Slider_forwards_constraints_and_labels()
    {
        var cut = Render<Slider>(p => p.Add(c => c.Values, new double[] { 20, 50 })
            .Add(c => c.ThumbLabels, new[] { "Start", "End" }).Add(c => c.PreserveThumbOrder, true)
            .Add(c => c.MinStepsBetweenThumbs, 3).Add(c => c.Inverted, true));
        var slider = cut.FindComponent<BradixSlider>().Instance;
        slider.PreserveThumbOrder.Should().BeTrue();
        slider.Inverted.Should().BeTrue();
        slider.MinStepsBetweenThumbs.Should().Be(3);
        cut.Find("[role=slider]").GetAttribute("aria-label").Should().Be("Start");
    }

    [Test]
    public async Task Completed_codes_are_filtered_masked_and_submitted_once()
    {
        int submissions = 0;
        string? completed = null, rejected = null;
        var cut = Render<InputOtp>(p => p.Add(c => c.Length, 3).Add(c => c.Masked, true)
            .Add(c => c.ValidationType, "numeric").Add(c => c.AutoSubmit, true)
            .Add(c => c.SanitizeValue, value => value.Replace("-", ""))
            .Add(c => c.OnInvalidChange, value => rejected = value)
            .Add(c => c.OnComplete, value => completed = value)
            .Add(c => c.OnAutoSubmit, _ => submissions++)
            .AddChildContent<InputOtpSlot>(s => s.Add(c => c.Index, 0)));
        await cut.Find("input[type=password]").InputAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "1-x23" });
        await cut.Find("input").InputAsync(new Microsoft.AspNetCore.Components.ChangeEventArgs { Value = "123" });
        completed.Should().Be("123");
        rejected.Should().Be("x");
        submissions.Should().Be(1);
        cut.Find("[data-slot=input-otp-slot]").TextContent.Should().Contain("\u2022");
    }

    [Test]
    public async Task Confirmation_reports_a_decision_and_hides_resolved_actions()
    {
        bool? decision = null;
        var cut = Render<Confirmation>(p => p.Add(c => c.DecisionChanged, value => decision = value));
        await cut.FindAll("button")[1].ClickAsync();
        decision.Should().BeTrue();
        cut.Render(p => p.Add(c => c.Decision, decision));
        cut.FindAll("button").Should().BeEmpty();
    }

    [Test]
    public void Radio_cards_and_segments_render_selected_items()
    {
        var cards = Render<RadioCards>(p => p.Add(c => c.DefaultValue, "one")
            .AddChildContent<RadioCardsItem>(i => i.Add(c => c.Value, "one").AddChildContent("One")));
        cards.Find("[role=radio]").GetAttribute("aria-checked").Should().Be("true");
        var segments = Render<SegmentedControl>(p => p.Add(c => c.DefaultValue, "two")
            .AddChildContent<SegmentedControlItem>(i => i.Add(c => c.Value, "two").AddChildContent("Two")));
        segments.Find("[role=radio]").GetAttribute("aria-checked").Should().Be("true");
    }

    [Test]
    public void Toolbar_uses_the_bradix_roving_focus_group()
    {
        var cut = Render<Toolbar>(p => p.AddChildContent<ToolbarButton>(i => i.AddChildContent("Save")));
        cut.Find("[role=toolbar] button").TextContent.Trim().Should().Be("Save");
    }
}
