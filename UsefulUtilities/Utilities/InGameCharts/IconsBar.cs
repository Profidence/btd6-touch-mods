using System;
using BTD_Mod_Helper.Api.Components;
using Il2CppInterop.Runtime;
using Il2CppInterop.Runtime.Attributes;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace UsefulUtilities.Utilities.InGameCharts;

/// <param name="BarInfo"></param>
/// <param name="Times">When to show an icon, sorted</param>
/// <param name="Start">The time at the left side of the bar</param>
/// <param name="End">The time at the right side of the bar</param>
public record struct IconsBarInfo(BarInfo BarInfo, float[] Times, float Start, float End);

/// <summary>
/// A bar with icons for the bloons, along a line that's usually much longer than the window.
/// There are only as many icons as can be seen at once, moved to where they're needed.
/// </summary>
[RegisterTypeInIl2Cpp(false)]
public class IconsBar(IntPtr ptr) : Bar(ptr)
{
    private const float IconScale = 1.5f;

    private sealed class Icon(Image image, RectTransform rect)
    {
        public readonly Image Image = image;
        public readonly RectTransform Rect = rect;
        public string? Sprite;
        public int Index = -1;
        public bool Shown;

        public void Show(bool show)
        {
            if (show == Shown) return;
            Shown = show;
            Image.gameObject.SetActive(show);
        }
    }

    private RectTransform holder = null!;
    private Icon?[] icons = [];
    private float[] times = [];
    private float start;
    private string? sprite;

    public static new IconsBar Create(int height)
    {
        // The icons take the place of the bar
        var iconsBar = Bar.Create<IconsBar>(height, false);

        iconsBar.label.RectTransform.pivot = new Vector2(1, 0.5f);
        iconsBar.label.Text.horizontalAlignment = HorizontalAlignmentOptions.Right;

        // Everything in here is skipped when the chart gets laid out, because this isn't part of a layout itself
        iconsBar.holder = iconsBar.AddPlainObject("Icons", iconsBar.transform);
        iconsBar.holder.SetAsFirstSibling();
        iconsBar.holder.anchorMin = Vector2.zero;
        iconsBar.holder.anchorMax = Vector2.one;
        iconsBar.holder.offsetMin = iconsBar.holder.offsetMax = Vector2.zero;

        return iconsBar;
    }

    /// <summary>
    /// The first one in a sorted list that's later than a time
    /// </summary>
    internal static int FirstAt(float[] sorted, float time)
    {
        int low = 0, high = sorted.Length;
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (sorted[middle] > time) high = middle;
            else low = middle + 1;
        }
        return low;
    }

    /// <summary>
    /// Mod Helper's own components call it every frame, which adds up with hundreds of them
    /// </summary>
    [HideFromIl2Cpp]
    private RectTransform AddPlainObject(string objectName, Transform parent)
    {
        var plain = new GameObject(objectName, Il2CppType.Of<RectTransform>()) { layer = gameObject.layer };
        var rect = plain.transform.Cast<RectTransform>();
        rect.SetParent(parent, false);
        return rect;
    }

    [HideFromIl2Cpp]
    public void UpdateFromInfo(IconsBarInfo info)
    {
        if (info.Times != times)
        {
            times = info.Times;
            foreach (var icon in icons)
            {
                if (icon != null) icon.Index = -1;
            }
        }

        sprite = info.BarInfo.Icon;
        start = info.Start;
        // The icons stay where they are in here while time passes, and this moves instead
        holder.offsetMin = holder.offsetMax = new Vector2(times[0] - start, 0);

        LayoutElement.minWidth = LayoutElement.preferredWidth = Math.Max(400, info.End - start) +
                                                                ModHelperWindow.Margin +
                                                                amount.Text.preferredWidth +
                                                                label.Text.preferredWidth;
    }

    /// <summary>
    /// Call after the layout is up to date
    /// </summary>
    /// <param name="hasTime">Whether there's time left in this frame to make another icon or change its picture</param>
    /// <returns>Whether all icons that can be seen are there. If not, call it again in the next frame.</returns>
    [HideFromIl2Cpp]
    public bool Refresh(Func<bool> hasTime)
    {
        var view = root.RectTransform;
        var viewRect = view.rect;
        var scale = view.lossyScale.x;

        // Keep the text at the right side of the window
        var right = view.position.x + scale * (viewRect.width / 2f - (root.ScrollRect.vScrollingNeeded ? 25 : 0));
        label.RectTransform.position = label.RectTransform.position with { x = right - scale * 100 };
        amount.RectTransform.position = amount.RectTransform.position with { x = right - scale * 10 };

        // What can be seen, in this bar's own coordinates
        var bounds = RectTransform.rect;
        var min = RectTransform.InverseTransformPoint(view.TransformPoint(viewRect.min));
        var max = RectTransform.InverseTransformPoint(view.TransformPoint(viewRect.max));

        int first = 0, end = 0;
        if (bounds.yMax >= min.y && bounds.yMin <= max.y)
        {
            // An icon's right edge is at its time
            first = FirstAt(times, min.x - bounds.xMin + start);
            end = Math.Max(first, FirstAt(times, max.x - bounds.xMin + start + barHeight * IconScale));
        }

        // Every bloon keeps the same icon for as long as it can be seen
        if (end - first > icons.Length)
        {
            Array.Resize(ref icons, end - first + 8);
            foreach (var icon in icons)
            {
                if (icon != null) icon.Index = -1;
            }
        }

        var finished = true;
        for (var i = first; i < end; i++)
        {
            ref var icon = ref icons[i % icons.Length];
            if (icon is { Shown: true } && icon.Index == i && icon.Sprite == sprite) continue;

            if ((icon == null || icon.Sprite != sprite) && !hasTime())
            {
                finished = false;
                if (icon != null) icon.Index = -1;
                continue;
            }

            icon ??= CreateIcon();
            if (icon.Sprite != sprite)
            {
                icon.Sprite = sprite;
                icon.Image.SetSprite(sprite);
            }
            icon.Index = i;
            icon.Rect.anchoredPosition = new Vector2(times[i] - times[0], 0);
            icon.Show(true);
        }

        foreach (var icon in icons)
        {
            if (icon != null && (icon.Index < first || icon.Index >= end)) icon.Show(false);
        }

        return finished;
    }

    [HideFromIl2Cpp]
    private Icon CreateIcon()
    {
        var rect = AddPlainObject("Icon", holder);
        rect.anchorMin = new Vector2(0, 0);
        rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(1, 0.5f);
        rect.sizeDelta = new Vector2(barHeight, 0);
        rect.localScale = IconScale * Vector3.one;

        var image = rect.gameObject.AddComponent<Image>();
        image.type = Image.Type.Sliced;
        image.pixelsPerUnitMultiplier = 3;
        image.raycastTarget = false;

        return new Icon(image, rect) { Shown = true };
    }
}
