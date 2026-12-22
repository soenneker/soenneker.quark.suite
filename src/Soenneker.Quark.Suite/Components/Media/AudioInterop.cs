using Microsoft.AspNetCore.Components;
using Soenneker.Blazor.Extensions.IJSObjectReferences;
using Soenneker.Blazor.Utils.ModuleImport.Abstract;
using System.Threading.Tasks;

namespace Soenneker.Quark;

public sealed class AudioInterop(IModuleImportUtil modules, QuarkOptions? options = null) : IAudioInterop
{
    private readonly string _path = QuarkAssetPath.JavaScript("./_content/Soenneker.Quark.Suite/js/audiointerop.js", options);

    public async ValueTask<AudioPlaybackState> Read(ElementReference audio)
    {
        var module = await modules.GetContentModuleReference(_path);
        return await module.InvokeWithContextAsync<AudioPlaybackState>("read", audio);
    }

    public async ValueTask Toggle(ElementReference audio)
    {
        var module = await modules.GetContentModuleReference(_path);
        await module.InvokeVoidWithContextAsync("toggle", audio);
    }

    public async ValueTask Seek(ElementReference audio, double seconds)
    {
        var module = await modules.GetContentModuleReference(_path);
        await module.InvokeVoidWithContextAsync("seek", audio, seconds);
    }

    public async ValueTask SetVolume(ElementReference audio, double volume)
    {
        var module = await modules.GetContentModuleReference(_path);
        await module.InvokeVoidWithContextAsync("setVolume", audio, volume);
    }

    public async ValueTask DisposeAsync() => await modules.DisposeContentModule(_path);
}
