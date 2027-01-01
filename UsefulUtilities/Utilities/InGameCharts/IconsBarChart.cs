using System;
using System.Diagnostics;
using System.Linq;
using BTD_Mod_Helper.Api.Components;
using Il2CppInterop.Runtime.Attributes;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;
namespace UsefulUtilities.Utilities.InGameCharts;

[RegisterTypeInIl2Cpp(false)]
public class IconsBarChart(IntPtr ptr) : BarChart(ptr)
{
    public override Bar CreateBar() => IconsBar.Create(barHeight);

    private const double MaxIconMilliseconds = 4;

    private int framesToRefresh;
    private bool iconsUnfinished;
    private int lastFrame;
    private Vector2 lastScroll;
    private Vector2 lastSize;

    /// <summary>
    /// Laying out every icon is slow, so only do it after new data, scrolling, resizing or being shown again.
    /// It's done twice because the scrollbars can appear or disappear from the first time.
    /// </summary>
    private void LateUpdate()
    {
        var scroll = ScrollRect.normalizedPosition;
        var size = RectTransform.rect.size;
        var frame = Time.frameCount;
        if (scroll != lastScroll || size != lastSize || frame != lastFrame + 1) framesToRefresh = 2;
        lastScroll = scroll;
        lastSize = size;
        lastFrame = frame;

        if (framesToRefresh > 0)
        {
            framesToRefresh--;
            LayoutRebuilder.ForceRebuildLayoutImmediate(ScrollContent);
        }
        else if (!iconsUnfinished) return;

        // Making icons and changing their pictures is the slowest part, so what takes too long is left for the next frame
        iconsUnfinished = false;
        var time = Stopwatch.StartNew();
        foreach (var iconsBar in activeBars.Values().OfIl2CppType<IconsBar>())
        {
            if (!iconsBar.Refresh(() => time.Elapsed.TotalMilliseconds < MaxIconMilliseconds)) iconsUnfinished = true;
        }
    }

    [HideFromIl2Cpp]
    public override void UpdateLayout(BarInfo[] barInfo)
    {
    }

    [HideFromIl2Cpp]
    public void UpdateBarsFromInfo(IconsBarInfo[] multiBarInfos)
    {
        UpdateBarsFromInfo(multiBarInfos.Select(info => info.BarInfo).ToArray());

        var barInfo = multiBarInfos.ToDictionary(info => info.BarInfo.Id);

        foreach (var (id, bar) in activeBars)
        {
            bar.Cast<IconsBar>().UpdateFromInfo(barInfo[id]);
        }

        framesToRefresh = 2;
    }

    public static new IconsBarChart Create(Info info)
    {
        var barChart = Create<IconsBarChart>(info);

        barChart.ScrollRect.horizontal = true;
        barChart.ContentSizeFitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        barChart.ScrollContent.RectTransform.pivot = new Vector2(0, 1);

        return barChart;
    }
}