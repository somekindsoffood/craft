using UnityEngine;

// 主界面、战斗与菜单共用逻辑像素。宽屏扩展左右视野，窄屏扩展上下视野。
internal static class GameUi
{
    internal static float ScaleFor(float width, float height) =>
        Mathf.Max(.01f, Mathf.Min(width / 1440f, height / 810f));

    internal static float Scale => ScaleFor(Screen.width, Screen.height);
    internal static float Width => Screen.width / Scale;
    internal static float Height => Screen.height / Scale;

    internal static Matrix4x4 Begin()
    {
        var previous = GUI.matrix;
        GUIUtility.ScaleAroundPivot(Vector2.one * Scale, Vector2.zero);
        return previous;
    }

    // 以同一绘制事件的鼠标位置为共同锚点。分组、滚动和局部缩放均已体现在局部指针坐标中。
    internal static Rect RootRect(Rect local, Vector2 rootPointer)
    {
        var pointer = Event.current.mousePosition;
        var matrix = GUI.matrix;
        Vector2 offset = matrix.MultiplyVector(local.position - pointer);
        Vector2 size = matrix.MultiplyVector(local.size);
        return new Rect(rootPointer + offset / Scale, size / Scale);
    }

    internal static void ScaleAt(float scale, Vector2 pivot)
    {
        GUI.matrix *= Matrix4x4.TRS(pivot * (1-scale), Quaternion.identity, new Vector3(scale,scale,1));
    }

    internal static void RotateAt(float angle, Vector2 pivot)
    {
        GUI.matrix *= Matrix4x4.TRS(pivot, Quaternion.Euler(0,0,angle),Vector3.one)
            * Matrix4x4.Translate(-pivot);
    }
}
