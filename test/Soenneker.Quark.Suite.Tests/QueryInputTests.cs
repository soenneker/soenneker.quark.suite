using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Threading;
using AwesomeAssertions;
using Bunit;
using Microsoft.Extensions.DependencyInjection;
using Soenneker.Bradix;

namespace Soenneker.Quark.Suite.Tests;

public sealed class QueryInputTests : BunitContext
{
    private readonly QueryInputTestInterop _interop = new();
    public QueryInputTests()
    {
        JSInterop.Mode = JSRuntimeMode.Loose;
        ComponentFactories.AddStub<Spinner>();
        Services.AddBradixSuiteAsScoped();
        Services.AddDefaultQuarkOptionsAsScoped();
        Services.AddSingleton<IInputInterop>(_interop);
    }

    [Test]
    public async Task Nested_fields_complete_one_segment_at_a_time_and_preserve_leaf_values()
    {
        QueryInputResult? parsed = null;
        var cut = Render<QueryInput>(p => p.Add(x => x.UseSuggestionLabels, true)
            .Add(x => x.Fields, [new("content:text:contains", "Contains", [new("a:b", "Some text")]), new("content:text:equals", "Equals")])
            .Add(x => x.ParsedChanged, result => parsed = result));
        await cut.Find("input").FocusAsync(new());
        foreach (string expected in new[] { "content:", "content:text:", "content:text:contains:" })
        {
            await cut.FindAll("[role=option]")[0].ClickAsync(new());
            cut.Instance.Value.Should().Be(expected);
            parsed!.Errors.Should().NotBeEmpty();
        }
        await cut.Find("[role=option]").ClickAsync(new());
        cut.Instance.Value.Should().Be("content:text:contains:\"Some text\" ");
        parsed!.Filters.Should().Equal(new QueryInputFilter("content:text:contains", "a:b"));
        parsed.Errors.Should().BeEmpty();
    }

    [Test]
    public void Only_configured_paths_consume_additional_colons()
    {
        QueryInputField[] fields = [new("content:contains", "Contains"), new("url", "URL")];
        var result = QueryInputParser.Parse("-content:contains:\"due at 9:30\" url:https://example.org", fields);
        result.Filters.Should().Equal(new QueryInputFilter("content:contains", "due at 9:30", true),
            new QueryInputFilter("url", "https://example.org"));
        result.Errors.Should().BeEmpty();
        QueryInputParser.Parse("content:unknown:value", fields).Errors.Should().NotBeEmpty();
    }

    [Test]
    [Arguments(false, "input")]
    [Arguments(true, "textarea")]
    public async Task Labels_preserve_selected_values_until_the_token_is_edited(bool multiline, string editor)
    {
        QueryInputResult? parsed = null;
        var cut = Render<QueryInput>(p => p.Add(x => x.Multiline, multiline)
            .Add(x => x.UseSuggestionLabels, true)
            .Add(x => x.Fields, [new("source", "source", [new("source-id", "Website form")])])
            .Add(x => x.ParsedChanged, value => parsed = value));
        await cut.Find(editor).FocusAsync(new());
        await cut.Find("[role=option]").ClickAsync(new());
        cut.WaitForAssertion(() => cut.FindAll("[role=option]").Should().HaveCount(1));
        await cut.Find("[role=option]").ClickAsync(new());
        cut.Instance.Value.Should().Be("source:\"Website form\" ");
        parsed!.Filters[0].Value.Should().Be("source-id");
        parsed.Expression.Should().Be(new QueryInputFilterExpression(new("source", "source-id")));
        _interop.Selection = null;
        await cut.Find(editor).InputAsync(new() { Value = "source:\"Website form\"" });
        parsed.Filters[0].Value.Should().Be("source-id");
        await cut.Find(editor).InputAsync(new() { Value = "first source:\"Website form\"" });
        parsed.Filters[0].Value.Should().Be("source-id");
        await cut.Find(editor).InputAsync(new() { Value = "source:\"Website form\"" });
        parsed.Filters[0].Value.Should().Be("source-id");
        await cut.Find(editor).InputAsync(new() { Value = "source:\"Website form\" urgent" });
        parsed.Filters[0].Value.Should().Be("source-id");
        await cut.Find(editor).InputAsync(new() { Value = "source:\"Different form\" urgent" });
        parsed.Filters[0].Value.Should().Be("Different form");
    }

    [Test]
    public void Parser_preserves_free_text_quotes_exclusions_and_repeated_filters()
    {
        QueryInputResult result = QueryInputParser.Parse("login bug state:open -assignee:me label:\"needs review\" label:bug \"literal:term\"");
        result.Text.Should().Be("login bug literal:term");
        result.Filters.Should().Equal(new QueryInputFilter("state", "open"), new QueryInputFilter("assignee", "me", true),
            new QueryInputFilter("label", "needs review"), new QueryInputFilter("label", "bug"));
        result.Errors.Should().BeEmpty();
    }

    [Test]
    public void Parser_reports_incomplete_and_unknown_filters_and_round_trips_escapes()
    {
        QueryInputParser.Parse("state: unknown:\"unfinished", [new("state", "State")]).Errors.Should().HaveCount(3);
        const string value = "a \"quote\" \\ folder:one";
        QueryInputParser.Parse("label:" + QueryInputParser.Quote(value)).Filters[0].Value.Should().Be(value);
    }

    [Test]
    public async Task Suggestions_complete_fields_and_quoted_values_and_escape_closes()
    {
        var cut = Render<QueryInput>(p => p.Add(x => x.Fields, [new("label", "Label", [new("needs review", "Needs review")])]));
        await cut.Find("input").FocusAsync(new());
        cut.FindAll("[role=option]").Should().HaveCount(1);
        await cut.Find("input").KeyDownAsync(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Enter" });
        cut.Instance.Value.Should().Be("label:");
        cut.WaitForAssertion(() => cut.FindAll("[role=option]").Should().HaveCount(1));
        await cut.Find("input").KeyDownAsync(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Enter" });
        cut.Instance.Value.Should().Be("label:\"needs review\" ");
        _interop.Selection = null;
        await cut.Find("input").InputAsync(new() { Value = "lab" });
        await cut.Find("input").KeyDownAsync(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Escape" });
        cut.FindAll("[role=listbox]").Should().BeEmpty();
    }

    [Test]
    [Arguments("source", true)]
    [Arguments("assigned", false)]
    public async Task Selecting_field_opens_async_values_without_typing(string field, bool mouse)
    {
        var response = new TaskCompletionSource<IReadOnlyList<SelectOption>>(TaskCreationOptions.RunContinuationsAsynchronously);
        QueryInputRequest? requested = null;
        var cut = Render<QueryInput>(p => p.Add(x => x.Fields, [new(field, field)])
            .Add(x => x.SuggestValues, (request, _) =>
            {
                requested = request;
                return new ValueTask<IReadOnlyList<SelectOption>>(response.Task);
            }));
        await cut.Find("input").FocusAsync(new());
        Task choose = mouse
            ? cut.Find("[role=option]").ClickAsync(new())
            : cut.Find("input").KeyDownAsync(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Enter" });
        await cut.WaitForAssertionAsync(() => requested.Should().NotBeNull(), TimeSpan.FromSeconds(10));
        cut.FindAll("[data-slot=query-input-loading]").Should().HaveCount(1);
        cut.Find("input").GetAttribute("aria-busy").Should().Be("true");
        requested!.Field.Should().Be(field);
        requested.Search.Should().BeEmpty();
        response.SetResult([new("option-id", "Available option")]);
        await choose;
        await cut.WaitForAssertionAsync(() => cut.FindAll("[data-slot=query-input-loading]").Should().BeEmpty(), TimeSpan.FromSeconds(10));
        cut.Find("input").GetAttribute("aria-busy").Should().Be("false");
        await cut.WaitForAssertionAsync(() => cut.Find("[role=option]").TextContent.Should().Be("Available option"), TimeSpan.FromSeconds(10));
        await cut.Find("[role=option]").ClickAsync(new());
        cut.Instance.Value.Should().Be(field + ":option-id ");
    }

    [Test]
    public async Task Completion_replaces_only_the_token_at_the_caret()
    {
        const string query = "bug state:op assignee:me";
        _interop.Selection = new InputSelectionSnapshot { Start = 12, End = 12, Value = query };
        var cut = Render<QueryInput>(p => p.Add(x => x.Value, query)
            .Add(x => x.Fields, [new("state", "State", [new("open", "Open")]), new("assignee", "Assignee")]));
        await cut.Find("input").FocusAsync(new());
        await cut.Find("input").KeyDownAsync(new Microsoft.AspNetCore.Components.Web.KeyboardEventArgs { Key = "Enter" });
        cut.Instance.Value.Should().Be("bug state:open assignee:me");
        _interop.Selection!.Start.Should().Be(14);
    }

    [Test]
    public async Task Blur_cancels_provider_and_ignores_its_late_result()
    {
        var response = new TaskCompletionSource<IReadOnlyList<SelectOption>>(TaskCreationOptions.RunContinuationsAsynchronously);
        CancellationToken token = default;
        var cut = Render<QueryInput>(p => p.Add(x => x.Value, "state:")
            .Add(x => x.Fields, [new("state", "State")])
            .Add(x => x.SuggestValues, (_, cancellation) => { token = cancellation; return new ValueTask<IReadOnlyList<SelectOption>>(response.Task); }));
        Task focus = cut.Find("input").FocusAsync(new());
        cut.WaitForAssertion(() => token.CanBeCanceled.Should().BeTrue());
        await cut.Find("input").BlurAsync(new());
        token.IsCancellationRequested.Should().BeTrue();
        cut.FindAll("[data-slot=query-input-loading]").Should().BeEmpty();
        cut.Find("input").GetAttribute("aria-busy").Should().Be("false");
        response.SetResult([new("open", "Open")]);
        await focus;
        cut.FindAll("[role=listbox]").Should().BeEmpty();
    }
    [Test]
    public async Task Or_completion_starts_a_new_group_and_restores_used_fields()
    {
        var cut = Render<QueryInput>(p => p.Add(x => x.AllowOr, true).Add(x => x.Value, "tag:bug state:open ")
            .Add(x => x.Fields, [new("state", "State"), new("tag", "Tag") { Repeatable = true }]));
        await cut.Find("input").FocusAsync(new());
        cut.FindAll("[role=option]").Count.Should().Be(2);
        await cut.FindAll("[role=option]")[1].ClickAsync(new());
        cut.Instance.Value.Should().Be("tag:bug state:open OR ");
        cut.WaitForAssertion(() => cut.FindAll("[role=option]")[0].TextContent.Trim().Should().Be("State:"));
    }

    [Test]
    public void Disabled_or_reports_operator_but_accepts_literal_values()
    {
        QueryInputParser.Parse("state:a OR state:b", null, false).Errors.Should().ContainSingle();
        QueryInputParser.Parse("state:OR", null, false).Errors.Should().BeEmpty();
    }

    [Test]
    public void Logical_operators_preserve_precedence_and_quoted_literals()
    {
        QueryInputResult result = QueryInputParser.Parse("state:open or state:closed AND -assignee:me urgent");
        result.Errors.Should().BeEmpty();
        result.Text.Should().Be("urgent");
        result.Expression.Should().Be(new QueryInputBinaryExpression(
            new QueryInputFilterExpression(new("state", "open")), QueryInputOperator.Or,
            new QueryInputBinaryExpression(
                new QueryInputBinaryExpression(new QueryInputFilterExpression(new("state", "closed")), QueryInputOperator.And,
                    new QueryInputFilterExpression(new("assignee", "me", true))), QueryInputOperator.And,
                new QueryInputTextExpression("urgent"))));
        QueryInputParser.Parse("\"AND\" \"OR\" label:OR").Text.Should().Be("AND OR");
        QueryInputParser.Parse(QueryInputParser.Quote("AND")).Expression.Should().Be(new QueryInputTextExpression("AND"));
    }

    [Test]
    [Arguments("AND state:open")]
    [Arguments("state:open OR")]
    [Arguments("state:open AND OR state:closed")]
    public void Logical_operators_require_operands(string query)
    {
        QueryInputParser.Parse(query).Errors.Should().NotBeEmpty();
    }

    [Test]
    public async Task Field_server_provider_receives_logical_context_and_limit()
    {
        QueryInputRequest? requested = null;
        var cut = Render<QueryInput>(p => p.Add(x => x.AllowOr, true).Add(x => x.Value, "state:open OR assignee:ja")
            .Add(x => x.MaxSuggestions, 1)
            .Add(x => x.Fields, [new("state", "State"), new("assignee", "Assignee")
            {
                SuggestValues = (request, _) =>
                {
                    requested = request;
                    return ValueTask.FromResult<IReadOnlyList<SelectOption>>([new("jake", "Jake"), new("jane", "Jane")]);
                }
            }])
            .Add(x => x.SuggestValues, (_, _) => throw new System.InvalidOperationException("Field provider should override global provider.")));
        await cut.Find("input").FocusAsync(new());
        requested!.Search.Should().Be("ja");
        requested.MaxSuggestions.Should().Be(1);
        requested.Parsed.Expression.Should().BeOfType<QueryInputBinaryExpression>().Which.Operator.Should().Be(QueryInputOperator.Or);
        cut.FindAll("[role=option]").Should().HaveCount(1);
        await cut.Find("[role=option]").ClickAsync(new());
        cut.Instance.Value.Should().Be("state:open OR assignee:jake ");
    }

    [Test]
    public async Task Superseded_lookup_does_not_hide_current_loading_spinner()
    {
        var first = new TaskCompletionSource<IReadOnlyList<SelectOption>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var second = new TaskCompletionSource<IReadOnlyList<SelectOption>>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var secondStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var cut = Render<QueryInput>(p => p.Add(x => x.Value, "state:")
            .Add(x => x.Fields, [new("state", "State")])
            .Add(x => x.SuggestValues, (_, _) =>
            {
                if (firstStarted.TrySetResult()) return new(first.Task);
                secondStarted.SetResult();
                return new(second.Task);
            }));
        Task focus = cut.Find("input").FocusAsync(new());
        await firstStarted.Task.WaitAsync(System.TimeSpan.FromSeconds(10));
        Task input = cut.Find("input").InputAsync(new() { Value = "state:o" });
        await secondStarted.Task.WaitAsync(System.TimeSpan.FromSeconds(10));
        first.SetResult([new("closed", "Closed")]);
        await focus;
        cut.FindAll("[data-slot=query-input-loading]").Should().HaveCount(1);
        cut.Find("input").GetAttribute("aria-busy").Should().Be("true");
        second.SetResult([]);
        await input;
        await cut.InvokeAsync(() =>
        {
            cut.FindAll("[data-slot=query-input-loading]").Should().BeEmpty();
            cut.Find("input").GetAttribute("aria-busy").Should().Be("false");
        });
    }

}
