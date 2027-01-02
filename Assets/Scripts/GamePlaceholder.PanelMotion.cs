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
        private float openedAt;

        internal PanelMotion BeginPanelMotion(PanelKind next, int id, Rect bounds)
        {
            if (next != kind || id != page)
            {
                kind = next;
                page = id;
                openedAt = Time.unscaledTime;
            }
            if (kind == PanelKind.Closed) return default;

            bool dialog = kind is PanelKind.Picker or PanelKind.ShopDialog;
            float elapsed = Time.unscaledTime - openedAt;
            float duration = dialog ? .15f : .19f;
            if (elapsed >= duration) return default;
            float remaining = 1f - Mathf.Clamp01(elapsed / duration);
            return new PanelMotion(bounds, dialog, remaining * remaining * remaining);
        }
    }

    // 输入、布局和绘制经过同一个变换，退出作用域即恢复，避免影响导航和悬浮信息。
    private readonly struct PanelMotion : System.IDisposable
    {
        private readonly Matrix4x4 matrix;
        private readonly Color color;
        private readonly Rect bounds;
        private readonly float remaining;
        private readonly bool dialog;

        internal PanelMotion(Rect bounds, bool dialog, float remaining)
        {
            this.bounds = bounds;
            this.dialog = dialog;
            this.remaining = remaining;
            matrix = GUI.matrix;
            color = GUI.color;
            if (dialog)
            {
                GameUi.ScaleAt(1f - .037f * remaining, bounds.center);
                GUI.color = new Color(color.r, color.g, color.b, color.a * (1f - .55f * remaining));
            }
            else
            {
                // 整页由略大过渡至原尺寸，四边始终铺满。统一压暗可避免多层背景相互透出。
                GameUi.ScaleAt(1f + .018f * remaining, bounds.center);
            }
        }

        public void Dispose()
        {
            if (remaining <= 0) return;
            GUI.matrix = matrix;
            GUI.color = color;
            if (!dialog) PartySkin.Fill(bounds, new Color(.055f, .035f, .025f, .34f * remaining));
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
