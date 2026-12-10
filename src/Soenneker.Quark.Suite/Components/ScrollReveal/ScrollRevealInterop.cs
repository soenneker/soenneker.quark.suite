using System.Text.Json;
using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using Soenneker.Blazor.Extensions.IJSObjectReferences;
using Soenneker.Blazor.Utils.ModuleImport.Abstract;
using Soenneker.Extensions.CancellationTokens;
using Soenneker.Utils.CancellationScopes;

namespace Soenneker.Quark;

public sealed class ScrollRevealInterop : IScrollRevealInterop, IAsyncDisposable
{
    private readonly string ModulePath;

    private readonly IModuleImportUtil _moduleImportUtil;
    private readonly CancellationScope _cancellationScope = new();

    public ScrollRevealInterop(IModuleImportUtil moduleImportUtil, QuarkOptions? quarkOptions = null)
    {
        ModulePath = QuarkAssetPath.JavaScript("./_content/Soenneker.Quark.Suite/js/scrollrevealinterop.js", quarkOptions);
        _moduleImportUtil = moduleImportUtil;
    }

    public ValueTask Initialize(ElementReference element, ScrollRevealInteropOptions options, CancellationToken cancellationToken = default) =>
        Initialize(element, options, null, cancellationToken);

    public async ValueTask Initialize(ElementReference element, ScrollRevealInteropOptions options, DotNetObjectReference<ScrollReveal>? callback, CancellationToken cancellationToken = default)
    {
        var linked = _cancellationScope.CancellationToken.Link(cancellationToken, out var source);

        using (source)
        {
            var module = await _moduleImportUtil.GetContentModuleReference(ModulePath, linked);
            await module.InvokeVoidWithContextAsync("initialize", linked, element, JsonSerializer.SerializeToElement(options, QuarkInteropJsonContext.Default.ScrollRevealInteropOptions), callback);
        }
    }

    public async ValueTask Destroy(ElementReference element, CancellationToken cancellationToken = default)
    {
        var linked = _cancellationScope.CancellationToken.Link(cancellationToken, out var source);

        using (source)
        {
            var module = await _moduleImportUtil.GetContentModuleReference(ModulePath, linked);
            await module.InvokeVoidWithContextAsync("destroy", linked, element);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _cancellationScope.DisposeAsync();
        await _moduleImportUtil.DisposeContentModule(ModulePath);
    }

}
