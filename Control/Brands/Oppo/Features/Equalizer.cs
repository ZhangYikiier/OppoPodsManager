using OppoPodsManager.Control.Brands.Oppo.Models;
using OppoPodsManager.Control.Core.Models;

namespace OppoPodsManager.Control.Brands.Oppo.Features;

// 解析当前均衡器预设并写入业务状态。
public sealed class Equalizer
{
    private readonly BusinessState _state;
    private readonly DeviceCapability _capability;

    public Equalizer(BusinessState state, DeviceCapability capability)
    {
        _state = state;
        _capability = capability;
    }

    public void ApplyCurrentPreset(ReadOnlySpan<byte> payload)
    {
        if (payload.Length == 0)
        {
            return;
        }

        var offset = payload.Length > 1 && payload[0] == 0 ? 1 : 0;
        if (payload.Length <= offset)
            return;

        var presetId = payload[offset];
        var presetName = presetId < _capability.EqualizerPresets.Count
            ? _capability.EqualizerPresets[presetId]
            : null;
        _state.SetEqualizer(new EqualizerSnapshot(presetId, presetName));
    }
}
