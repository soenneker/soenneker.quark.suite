using System;

namespace Soenneker.Quark;

/// <summary>Share one instance among Cartesian charts to synchronize cursors and brush zoom by X coordinate
/// (or by sample index for categorical axes). Enable range selection and zoom on the source chart.</summary>
public sealed class ChartLink
{
    internal event Action<Chart, double?>? CursorChanged;
    internal event Action<Chart, double?, double?>? RangeChanged;

    internal void Move(Chart source, double? x) => CursorChanged?.Invoke(source, x);
    internal void Zoom(Chart source, double? low, double? high) => RangeChanged?.Invoke(source, low, high);
}
