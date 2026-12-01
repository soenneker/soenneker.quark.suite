using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using Microsoft.JSInterop;
using Soenneker.Blazor.Extensions.IJSObjectReferences;
using Soenneker.Asyncs.Initializers;
using Soenneker.Blazor.Utils.ModuleImport.Abstract;
using Soenneker.Extensions.CancellationTokens;
using Soenneker.Utils.CancellationScopes;
using Soenneker.Utils.Json;

namespace Soenneker.Quark;

public sealed class NodeEditorInterop : INodeEditorInterop
{
    private readonly string _modulePath;

    private readonly IModuleImportUtil _moduleImportUtil;
    private readonly AsyncInitializer _initializer;
    private readonly CancellationScope _cancellationScope = new();

    public NodeEditorInterop(IModuleImportUtil moduleImportUtil, QuarkOptions? quarkOptions = null)
    {
        _modulePath = QuarkAssetPath.JavaScript("./_content/Soenneker.Quark.Suite/js/nodeeditorinterop.js", quarkOptions);
        _moduleImportUtil = moduleImportUtil;
        _initializer = new AsyncInitializer(InitializeModule);
    }

    private async ValueTask InitializeModule(CancellationToken token)
    {
        await _moduleImportUtil.GetContentModuleReference(_modulePath, token);
    }

    public ValueTask Initialize(string id, NodeEditorOptions options, DotNetObjectReference<NodeEditor> callbackReference,
        CancellationToken cancellationToken = default) =>
        Invoke("initialize", cancellationToken, id, JsonUtil.Serialize(options, QuarkInteropJsonContext.Default.NodeEditorOptions), callbackReference);

    public ValueTask Refresh(string id, NodeEditorOptions options, string? selectedNodeId, IReadOnlyList<string> selectedNodeIds, string? selectedEdgeId,
        CancellationToken cancellationToken = default) =>
        Invoke("refresh", cancellationToken, id, JsonUtil.Serialize(options, QuarkInteropJsonContext.Default.NodeEditorOptions), selectedNodeId, JsonSerializer.SerializeToElement(selectedNodeIds, QuarkInteropJsonContext.Default.IReadOnlyListString), selectedEdgeId);

    public async ValueTask<Dictionary<string, double[]>> LoadLayout(string key, CancellationToken cancellationToken = default)
    {
        var linked = _cancellationScope.CancellationToken.Link(cancellationToken, out var source);
        using (source)
        {
            await _initializer.Init(linked);
            var module = await _moduleImportUtil.GetContentModuleReference(_modulePath, linked);
            var payload = await module.InvokeWithContextAsync<JsonElement>("loadLayout", linked, key);
            return payload.Deserialize(QuarkInteropJsonContext.Default.DictionaryStringDoubleArray) ?? new();
        }
    }

    public ValueTask SaveLayout(string key, NodeEditorNodePositionChangedEventArgs[] changes, CancellationToken cancellationToken = default) =>
        Invoke("saveLayout", cancellationToken, key, JsonSerializer.SerializeToElement(changes, QuarkInteropJsonContext.Default.NodeEditorNodePositionChangedEventArgsArray));

    public ValueTask ZoomBy(string id, double delta, CancellationToken cancellationToken = default) =>
        Invoke("zoomBy", cancellationToken, id, delta);

    public ValueTask FitView(string id, CancellationToken cancellationToken = default) =>
        Invoke("fitView", cancellationToken, id);

    public ValueTask ResetView(string id, CancellationToken cancellationToken = default) =>
        Invoke("resetView", cancellationToken, id);

    public async ValueTask<NodeEditorGraphPoint> ClientToGraph(string id, double clientX, double clientY, CancellationToken cancellationToken = default)
    {
        var linked = _cancellationScope.CancellationToken.Link(cancellationToken, out var source);

        using (source)
        {
            await _initializer.Init(linked);
            var module = await _moduleImportUtil.GetContentModuleReference(_modulePath, linked);
            var payload = await module.InvokeWithContextAsync<JsonElement?>("clientToGraphPoint", linked, id, clientX, clientY);
            return QuarkInteropJson.Deserialize(payload, QuarkInteropJsonContext.Default.NodeEditorGraphPoint)!;
        }
    }

    public ValueTask Destroy(string id, CancellationToken cancellationToken = default) =>
        Invoke("destroy", cancellationToken, id);

    private async ValueTask Invoke(string identifier, CancellationToken cancellationToken, params object?[] args)
    {
        var linked = _cancellationScope.CancellationToken.Link(cancellationToken, out var source);

        using (source)
        {
            await _initializer.Init(linked);
            var module = await _moduleImportUtil.GetContentModuleReference(_modulePath, linked);
            await module.InvokeVoidWithContextAsync(identifier, linked, args);
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _moduleImportUtil.DisposeContentModule(_modulePath);
        await _initializer.DisposeAsync();
        await _cancellationScope.DisposeAsync();
    }
}
