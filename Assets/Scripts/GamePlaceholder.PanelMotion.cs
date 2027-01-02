using UnityEngine;

public sealed partial class GamePlaceholder
{
    // 每层只记录页面身份。选中物品、换筛选或翻页都不重新播放。
    private PanelEntrance townEntrance, mapEntrance, shopEntrance, pickerEntrance;

    private enum PanelKind { Closed, Building, Tool, Station, Trade, MapTab, ShopDialog, Picker }

    private struct PanelEntrance
    {
        private PanelKind kind;
        private int page;
        private float elapsed, lastPaint;

        internal PanelMotion BeginPanelMotion(PanelKind next, int id, Rect bounds)
        {
            // 首次真正画出页面才开始计时，布局与鼠标事件不推进动画。
            if (Event.current.type != EventType.Repaint) return default;
            float now = Time.unscaledTime;
            if (next != kind || id != page)
            {
                kind = next;
                page = id;
                elapsed = 0f;
                lastPaint = now;
            }
            if (kind == PanelKind.Closed) return default;

            bool dialog = kind is PanelKind.Picker or PanelKind.ShopDialog;
            float duration = dialog ? .16f : .21f;
            if (elapsed >= duration) return default;

            // 首帧加载图集较慢时也保留中间帧，避免从最暗直接跳到最亮。
            elapsed += Mathf.Clamp(now - lastPaint, 0f, 1f / 30f);
            lastPaint = now;
            float opacity = Mathf.SmoothStep(dialog ? .18f : .26f, 0f, elapsed / duration);
            return new PanelMotion(bounds, opacity);
        }
    }

    // 只在内容画完后统一渐亮。字体、描边、图标和点击区域始终使用最终像素坐标。
    private readonly struct PanelMotion : System.IDisposable
    {
        private readonly Rect bounds;
        private readonly float opacity;

        internal PanelMotion(Rect bounds, float opacity)
        {
            this.bounds = bounds;
            this.opacity = opacity;
        }

        public void Dispose()
        {
            if (opacity > 0f) PartySkin.Fill(bounds, new Color(.06f, .04f, .025f, opacity));
        }
    }

    private PanelMotion EnterTownPage()
    {
        Rect view = new(0, 0, GameUi.Width, GameUi.Height);
        if (cityTool != CityTool.None)
            return townEntrance.BeginPanelMotion(PanelKind.Tool, (int)cityTool, view);
        if (tradeHallOpen)
            return townEntrance.BeginPanelMotion(PanelKind.Trade, guildHall ? 1 : 0, view);
        if (blacksmithInterfaceOpen)
            return townEntrance.BeginPanelMotion(selectedBlacksmithFunction < 0 ? PanelKind.Closed : PanelKind.Station,
                selectedBlacksmithFunction, view);
        return townEntrance.BeginPanelMotion(activeBuildingIndex < 0 ? PanelKind.Closed : PanelKind.Building,
            activeBuildingIndex, view);
    }
}
