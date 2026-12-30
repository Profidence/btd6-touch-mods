using System;
using System.Collections.Generic;
using System.Linq;
using BTD_Mod_Helper.Api.Components;
using Il2CppInterop.Runtime.Attributes;
using BTD_Mod_Helper.Api.Enums;
using Il2CppTMPro;
using MelonLoader;
using UnityEngine;
using UnityEngine.UI;

namespace UsefulUtilities.Utilities.InGameCharts;

public record struct IconsBarInfo(BarInfo BarInfo, float[] Positions);

/// <summary>
/// A bar with an icon for every bloon, along a line that's usually much longer than the window.
/// A late round has hundreds of them, so there are only as many icons as can be seen at once, moved to where they're needed.
/// </summary>
[RegisterTypeInIl2Cpp(false)]
public class IconsBar(IntPtr ptr) : Bar(ptr)
{
    private const float IconScale = 1.5f;

    private readonly List<ModHelperImage> icons = [];
    private readonly List<float> iconPositions = [];
    private int shownIcons;
    private string? shownSprite;
    private float[] positions = [];

    public static new IconsBar Create(int height)
    {
        var iconsBar = Bar.Create<IconsBar>(height);

        // The icons take the place of both of these
        iconsBar.icon.gameObject.Destroy();
        iconsBar.bar.SetActive(false);

        iconsBar.label.RectTransform.pivot = new Vector2(1, 0.5f);
        iconsBar.label.Text.horizontalAlignment = HorizontalAlignmentOptions.Right;

        return iconsBar;
    }

    [HideFromIl2Cpp]
    public void UpdateFromInfo(IconsBarInfo iconsBarInfo)
    {
        positions = iconsBarInfo.Positions;

        LayoutElement.minWidth = LayoutElement.preferredWidth = Math.Max(400, positions.Max()) +
                                                                ModHelperWindow.Margin +
                                                                amount.Text.preferredWidth +
                                                                label.Text.preferredWidth;

        var sprite = iconsBarInfo.BarInfo.Icon;
        if (sprite == shownSprite) return;
        shownSprite = sprite;
        foreach (var image in icons)
        {
            image.Image.SetSprite(sprite);
        }
    }

    /// <summary>
    /// Call after the layout is up to date
    /// </summary>
    public void Refresh()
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

        var count = 0;
        if (bounds.yMax >= min.y && bounds.yMin <= max.y)
        {
            foreach (var position in positions)
            {
                // The position is the icon's right edge
                var x = bounds.xMin + position;
                if (x < min.x || x - barHeight * IconScale > max.x) continue;

                if (count == icons.Count) AddIcon();
                if (iconPositions[count] != position)
                {
                    icons[count].RectTransform.anchoredPosition = new Vector2(position, 0);
                    iconPositions[count] = position;
                }
                count++;
            }
        }

        for (var i = shownIcons; i < count; i++) icons[i].SetActive(true);
        for (var i = count; i < shownIcons; i++) icons[i].SetActive(false);
        shownIcons = count;
    }

    private void AddIcon()
    {
        var image = AddImage(new Info("Icon" + icons.Count, InfoPreset.FillParent), shownSprite);
        image.Image.type = Image.Type.Sliced;
        image.Image.pixelsPerUnitMultiplier = 3;
        image.transform.SetAsFirstSibling();

        var rect = image.RectTransform;
        rect.anchorMin = new Vector2(0, 0);
        rect.anchorMax = new Vector2(0, 1);
        rect.pivot = new Vector2(1, 0.5f);
        rect.sizeDelta = new Vector2(barHeight, 0);
        rect.localScale = IconScale * Vector3.one;
        image.SetActive(false);

        icons.Add(image);
        iconPositions.Add(float.NaN);
    }
}
