using System;
using System.Numerics;
using Dalamud.Bindings.ImGui;

namespace GearWarden.Services;

public static class GearWardenThemeService
{
    private static readonly (ImGuiCol Slot, Vector4 Color)[] DarkPalette =
    [
        // Backgrounds
        (ImGuiCol.WindowBg, FromHex(0x141C25)),
        (ImGuiCol.ChildBg, FromHex(0x1B2632)),
        (ImGuiCol.PopupBg, FromHex(0x202D39)),

        // Text and borders
        (ImGuiCol.Text, FromHex(0xE3EBF3)),
        (ImGuiCol.TextDisabled, FromHex(0x8A9BAE)),
        (ImGuiCol.Border, FromHex(0x3B5063)),
        (ImGuiCol.Separator, FromHex(0x3B5063)),

        // Buttons
        (ImGuiCol.Button, FromHex(0x293746)),
        (ImGuiCol.ButtonHovered, FromHex(0x354F63)),
        (ImGuiCol.ButtonActive, FromHex(0x304E60)),

        // Input fields
        (ImGuiCol.FrameBg, FromHex(0x202D39)),
        (ImGuiCol.FrameBgHovered, FromHex(0x304052)),
        (ImGuiCol.FrameBgActive, FromHex(0x354F63)),

        // Selection
        (ImGuiCol.Header, FromHex(0x304052)),
        (ImGuiCol.HeaderHovered, FromHex(0x354F63)),
        (ImGuiCol.HeaderActive, FromHex(0x304E60)),

        // Accents
        (ImGuiCol.CheckMark, FromHex(0x72C6E4)),
        (ImGuiCol.SliderGrab, FromHex(0x72C6E4)),
        (ImGuiCol.SliderGrabActive, FromHex(0x9BDAF0)),

        // Title Bar Colors
        (ImGuiCol.TitleBg, FromHex(0x141C25)),
        (ImGuiCol.TitleBgActive, FromHex(0x293E50)),
        (ImGuiCol.TitleBgCollapsed, FromHex(0x141C25)),

        // Table Colors
        (ImGuiCol.TableHeaderBg, FromHex(0x293746)),
        (ImGuiCol.TableBorderStrong, FromHex(0x3B5063)),
        (ImGuiCol.TableBorderLight, FromHex(0x293746)),
        (ImGuiCol.TableRowBg, FromHex(0x1B2632)),
        (ImGuiCol.TableRowBgAlt, FromHex(0x233140)),

        // Scrollbar Colors
        (ImGuiCol.ScrollbarBg, FromHex(0x141C25)),
        (ImGuiCol.ScrollbarGrab, FromHex(0x3B5063)),
        (ImGuiCol.ScrollbarGrabHovered, FromHex(0x4B657C)),
        (ImGuiCol.ScrollbarGrabActive, FromHex(0x5D7B94))
     ];

    private static Vector4 FromHex(uint color)
    {
        return new Vector4(
            ((color >> 16) & 0xFF) / 255f,
            ((color >> 8) & 0xFF) / 255f,
            (color & 0xFF) / 255f,
            1f);
    }

    public static IDisposable Apply(GearWardenTheme theme)
    {
        if (theme != GearWardenTheme.GearWardenDark)
            return new ThemeScope(0);

        int pushedColors = 0;

        try
        {
            foreach (var entry in DarkPalette)
            {
                ImGui.PushStyleColor(entry.Slot, entry.Color);
                pushedColors++;
            }

            return new ThemeScope(pushedColors);
        }
        catch
        {
            if (pushedColors > 0)
                ImGui.PopStyleColor(pushedColors);

            throw;
        }
    }

    private sealed class ThemeScope : IDisposable
    {
        private int colorCount;

        public ThemeScope(int colorCount)
        {
            this.colorCount = colorCount;
        }

        public void Dispose()
        {
            if (colorCount == 0)
                return;

            ImGui.PopStyleColor(colorCount);
            colorCount = 0;
        }
    }
}
