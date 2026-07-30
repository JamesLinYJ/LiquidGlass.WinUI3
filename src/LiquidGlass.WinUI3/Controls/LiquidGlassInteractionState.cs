// +-------------------------------------------------------------------------
//
//   LiquidGlass.WinUI3 - 指针交互状态
//
//   文件:       src/LiquidGlass.WinUI3/Controls/LiquidGlassInteractionState.cs
//
//   日期:       2026年07月31日
//   环境:       Microsoft Windows NT 10.0.29634.0 x64；.NET SDK 10.0.202；MSBuild 18.3.3.18118；Visual Studio Build Tools 18.5.11709.299；Windows App SDK 2.3.1
//   作者:       JamesLinYJ
//   协助:       Codex：GPT-5.6 Sol
// --------------------------------------------------------------------------

// 模块职责：集中维护玻璃表面的瞬时指针状态，确保禁用、取消和捕获丢失都能回到中性值。

namespace LiquidGlass.WinUI3;

internal struct LiquidGlassInteractionState
{
    private bool _isInteractive;

    public float Value { get; private set; }

    public bool SetIsInteractive(bool value)
    {
        bool changed = _isInteractive != value;
        _isInteractive = value;
        return Reset() || changed;
    }

    public bool TrySet(float value)
    {
        if (!_isInteractive)
        {
            return false;
        }

        float normalized = Math.Clamp(value, 0f, 1f);
        if (Value == normalized)
        {
            return false;
        }

        Value = normalized;
        return true;
    }

    public bool Reset()
    {
        if (Value == 0f)
        {
            return false;
        }

        Value = 0f;
        return true;
    }
}
