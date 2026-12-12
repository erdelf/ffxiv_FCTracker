namespace FCTracker.UI.Views;

using Dalamud.Bindings.ImGui;
using Dalamud.Game.Text;
using Dalamud.Interface;
using Dalamud.Interface.Components;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using ECommons;
using ECommons.DalamudServices;
using ECommons.ImGuiMethods;
using ECommons.IPC;
using Lumina.Excel.Sheets;
using NightmareUI.Censoring;
using Services;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

public class CharsView : IFCView
{
    public string Id => "chars";

    private static readonly Dictionary<string, string> HeaderTooltips = new()
    {
        ["Char"] = "Expert Delivery requires GC rank 6\nClick to log in",
        ["Combat Lvl"]    = "Highest combat class/job\nRecommended to go to 30 to unlock job and chocobo",
        ["Gathering Lvl"] = "Highest gathering class\nRetainers become self-sufficient at around level 55",
        ["Gil"]           = "Gil is required for the FC founding, house bidding/building, buying a workshop\nand potentially sub parts and repair materials.\n15.000 required for FC registration\n4.2 million required at minimum for House + Workshop\n6 million at being eligible for housing is a good starting point",
        ["Leves"]         = "Rough estimation\nLeves can be used for GC rank up via GC leves and FSH levelup in Costa del Sol\n71 leves required till GC rank 6 (Expert Delivery)\n100 leves typically used for FSH",
        ["Ventures"]      = "Number of ventures\nVentures are required for retainers\n100 ventures required from level 1 to level 55 (roughly self-sufficiency)"
    };

    public (string Title, string Subtitle) GetHeaderInfo(FCViewContext ctx) =>
        ("Characters", $"{GetCharacters(ctx.Data).Count} Chars pending");

    public void Draw(FCViewContext ctx)
    {
        using ImRaii.ChildDisposable scrollArea = ImRaii.Child("##UpcomingScroll", Vector2.Zero, false);
        if (!scrollArea.Success) 
            return;

        ImGui.SetCursorPos(new Vector2(14, 12));

        DrawReadyBanner(ctx);
        DrawTimeline(ctx);
    }

    public static IReadOnlyList<CharData> GetCharacters(IFCDataProvider dataProvider)
    {
        ICharDataProvider charData = dataProvider.CharData();
        IReadOnlyList<CharData> chars = Configuration.Instance.CharViewData.CharsWithFC ?
                                            Configuration.Instance.CharViewData.CharsWithFCWithHouse ?
                                                charData.GetAllChars() :
                                                charData.GetAllCharsWithFCHouse() :
                                            charData.GetAllCharsWithoutFC();
        return chars;
    }


    private static void DrawReadyBanner(FCViewContext ctx)
    {
        using (ImRaii.PushColor(ImGuiCol.ChildBg, FCTrackerTheme.AccentGreenDim))
        using (ImRaii.PushColor(ImGuiCol.Border, FCTrackerTheme.AccentGreen with { W = 0.3f }))
        {
            using ImRaii.ChildDisposable banner = ImRaii.Child("##ConfigBanner", new Vector2(ImGui.GetContentRegionAvail().X - 28, 36), true);
            if (!banner.Success) 
                return;

            ImGui.SetCursorPos(new Vector2(12, 8));

            using (ImRaii.PushColor(ImGuiCol.Text, FCTrackerTheme.AccentGreen))
            {
                CharViewData charViewData = Configuration.Instance.CharViewData;

                bool save = false;

                if (FCTrackerWidgets.Checkbox($"Show Chars with FCs", ref charViewData.CharsWithFC))
                    save = true;

                if(charViewData.CharsWithFC)
                {
                    ImGui.SameLine();
                    if(FCTrackerWidgets.Checkbox($"Show Chars with FCs with Houses", ref charViewData.CharsWithFCWithHouse))
                        save = true;
                }
                ImGuiComponents.HelpMarker("This is not what this is designed for, but we carry enough data for it to be valuable regardless. maybe");

                ImGui.SameLine(0, 15);

                if (FCTrackerWidgets.Checkbox($"Show only highest combat level", ref charViewData.ShowOnlyHighestCombatLevel))
                    save = true;

                if (save)
                {
                    Configuration.Instance.CharViewData = charViewData;
                    Configuration.Instance.Save();
                }
            }
        }

        ImGui.SetCursorPosY(ImGui.GetCursorPosY() + 12);
    }

    private static void DrawTimeline(FCViewContext ctx)
    {
        IReadOnlyList<CharData> chars = GetCharacters(ctx.Data);
        if (chars.Count == 0)
        {
            ImGui.SetCursorPos(new Vector2(14, ImGui.GetCursorPosY() + 20));
            FCTrackerWidgets.IconLabel(FCTrackerTheme.TextSecondary, FontAwesomeIcon.CalendarAlt,
                "No Chars without FC.");
            return;
        }

        const ImGuiTableFlags flags = ImGuiTableFlags.ScrollY        |
                                      ImGuiTableFlags.PadOuterX      |
                                      ImGuiTableFlags.SizingFixedFit |
                                      ImGuiTableFlags.Resizable;


        using ImRaii.TableDisposable table = ImRaii.Table("##CharTable", 7, flags);
        if (!table.Success) 
            return;

        IEnumerable<IGrouping<World, CharData>> charWorlds = chars.GroupBy(ch => ch.World!.Value).OrderBy(g => g.Key.Unknown0);

        ImGui.TableSetupScrollFreeze(0, 1);
        ImGui.TableSetupColumn("Char",          ImGuiTableColumnFlags.WidthFixed, 150);
        ImGui.TableSetupColumn("Combat Lvl",    ImGuiTableColumnFlags.WidthFixed, 20);
        ImGui.TableSetupColumn("Gathering Lvl", ImGuiTableColumnFlags.WidthFixed, 20);
        ImGui.TableSetupColumn("Gil",           ImGuiTableColumnFlags.WidthFixed, 60);
        ImGui.TableSetupColumn("Leves",         ImGuiTableColumnFlags.WidthFixed, 50);
        ImGui.TableSetupColumn("Ventures",      ImGuiTableColumnFlags.WidthFixed, 50);
        ImGui.TableSetupColumn("##Spacer",      ImGuiTableColumnFlags.WidthStretch);

        using (ImRaii.PushColor(ImGuiCol.TableHeaderBg, FCTrackerTheme.BackgroundHeader))
        using (ImRaii.PushColor(ImGuiCol.Text, FCTrackerTheme.TextSecondary))
            FCTrackerWidgets.TableHeadersRowWithTooltips(HeaderTooltips);

        foreach (IGrouping<World, CharData> charGroup in charWorlds)
            DrawSection(charGroup.Key, [.. charGroup]);
    }

    private static void DrawWorldGroupHeader(World world, List<CharData> chars)
    {
        int worldCount = chars.Count;

        ImGui.TableNextRow();
        ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(FCTrackerTheme.BackgroundSidebar));

        ImGui.TableNextColumn();
        FCTrackerWidgets.IconLabel(FCTrackerTheme.TextPrimary, FCTrackerTheme.GetRegionIcon(FCTrackerTheme.RegionString(world)), Censor.World(world.Name.ExtractText()));

        if (!string.IsNullOrEmpty(Svc.Data.GetExcelSheet<WorldDCGroupType>().GetRowOrDefault(world.Unknown0)?.Name.ExtractText()))
        {
            ImGui.SameLine();
            FCTrackerWidgets.ColoredText(FCTrackerTheme.TextMuted, $"·  {Svc.Data.GetExcelSheet<WorldDCGroupType>().GetRowOrDefault(world.Unknown0)?.Name.ExtractText()}");
        }

        ImGui.TableNextColumn();
        ImGui.TableNextColumn();
        ImGui.TableNextColumn();

        FCTrackerWidgets.ColoredText(FCTrackerTheme.TextMuted, $"{worldCount}");
    }

    private static void DrawSection(World world, List<CharData> chars)
    {
        DrawWorldGroupHeader(world, chars);
        ImGui.TableNextRow();
        ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(FCTrackerTheme.BackgroundSidebar));

        foreach (CharData ch in chars)
            DrawItem(ch);
    }

    private static void DrawItem(CharData ch)
    {
        ImGui.TableNextRow();

        if (ch.CID == FCTrackerPlugin.LoggedInCID)
        {
            ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, FCTrackerTheme.RowHighlightColor);
        }
        else
        {
            ulong? chFC = ch.FC;
            if (chFC != null)
                if(Configuration.Instance.AllFCData.TryGetValue(chFC.Value, out FCData? fcData))
                    if(fcData.IsEligible)
                        ImGui.TableSetBgColor(ImGuiTableBgTarget.RowBg0, ImGui.GetColorU32(FCTrackerTheme.AccentGreenDim));
        }

        ImGui.TableNextColumn();

        bool selectable = false;

        if (ch.SourceData.ImportSourceConfig == null)
        {
            selectable = ImGui.Selectable("##CharCell" + ch.CID);
            ImGui.SetItemAllowOverlap();
            ImGui.SameLine(0, 0);
        }

        ImGuiHelpers.CompileSeStringWrapped($"<icon({(uint)PlayerHelper.GetGCFontIcon(ch.GrandCompany)})>");

        ImGui.SameLine(0, 4);
        FCTrackerWidgets.ColoredText(FCTrackerTheme.GetRankColor(ch.GrandCompanyRank), $"{ch.GrandCompanyRank}");

        ImGui.SameLine(0, 8);
        FCTrackerWidgets.ColoredText(FCTrackerTheme.TextPrimary, Censor.Character(ch.Name));

        if (selectable)
            ECommonsIPC.Lifestream.ChangeCharacter(ch.Name, ch.WorldName);

        ImGui.TableNextColumn();

        if (!ch.LevelsCombat.IsNullOrEmpty())
        {
            int count = Configuration.Instance.CharViewData.ShowOnlyHighestCombatLevel ? 1 : ch.LevelsCombatResolved.Count;
            for (int index = 0; index < count; index++)
            {
                (ClassJob cj, short level) = ch.LevelsCombatResolved[index];
                FCTrackerWidgets.ColoredText(FCTrackerTheme.GetPlayerCombatLevelColor(level), level.ToString());
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip(cj.Name.ExtractText());

                if (index < count - 1)
                {
                    ImGui.SameLine(0, 0);
                    FCTrackerWidgets.ColoredText(FCTrackerTheme.TextSecondary, "/");
                    ImGui.SameLine(0, 0);
                }
            }
        }

        ImGui.TableNextColumn();

        if(!ch.LevelsGathering.IsNullOrEmpty())
        {
            int count = ch.LevelsGatheringResolved.Count;
            for (int index = 0; index < count; index++)
            {
                (ClassJob cj, short level) = ch.LevelsGatheringResolved[index];
                FCTrackerWidgets.ColoredText(FCTrackerTheme.GetPlayerGatheringLevelColor(level), level.ToString());
                if (ImGui.IsItemHovered())
                    ImGui.SetTooltip(cj.Name.ExtractText());

                if (index < count - 1)
                {
                    ImGui.SameLine(0,0);
                    FCTrackerWidgets.ColoredText(FCTrackerTheme.TextSecondary, "/");
                    ImGui.SameLine(0,0);
                }
            }
        }

        ImGui.TableNextColumn();

        
        int gilCount = ch.InventoryData.Gil;
        FCTrackerWidgets.ColoredText(FCTrackerTheme.GetPlayerGilColor(gilCount), $"{gilCount:##,#0}{SeIconChar.Gil.ToIconString()}");

        ImGui.TableNextColumn();

        FCTrackerWidgets.ColoredText(FCTrackerTheme.GetPlayerLeveColor(ch.LeveAllowancesNow), ch.LeveAllowancesNow.ToString());

        ImGui.TableNextColumn();

        int ventureCount = ch.InventoryData.Ventures;
        FCTrackerWidgets.ColoredText(FCTrackerTheme.GetPlayerVentureColor(ventureCount), ventureCount.ToString());

        ImGui.TableNextColumn();

        using (ImRaii.Disabled(!ImGui.GetIO().KeyCtrl))
        using (ImRaii.PushColor(ImGuiCol.Button, FCTrackerTheme.AccentRed with { W = 0.15f.Scale() }))
        using (ImRaii.PushColor(ImGuiCol.Text, FCTrackerTheme.AccentRed))
        using (ImRaii.PushFont(UiBuilder.IconFont))
        {
            if (ImGui.Button($"{FontAwesomeIcon.TrashAlt.ToIconString()}###deleteData{ch.CID}", new Vector2(28f.Scale(), 0)))
            {
                if (ch.FC != null)
                    if (Configuration.Instance.AllFCData.TryGetValue(ch.FC.Value, out FCData? fcData))
                        fcData.MemberCIDsResolved = null;

                Configuration.Instance.GatheredData.CharByCID.Remove(ch.CID);
                Configuration.Instance.Save();
            }
        }
        if (ImGui.IsItemHovered())
            ImGui.SetTooltip("Clear char data\nHold Ctrl to enable");
    }
}
