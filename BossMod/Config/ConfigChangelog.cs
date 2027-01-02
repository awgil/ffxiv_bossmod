using Dalamud.Bindings.ImGui;
using Dalamud.Interface.Utility;
using Dalamud.Interface.Utility.Raii;
using System.Reflection;

namespace BossMod;

public sealed record class VersionedField(ConfigNode Node, FieldInfo FieldInfo, Version AddedVersion)
{
    public string FieldKey => $"{Node}.{FieldInfo.Name}";
}

abstract class ChangelogNotice
{
    public abstract Version Since { get; }
    public abstract void Draw();

    protected void Bullet(string txt)
    {
        ImGui.Bullet();
        ImGui.SameLine();
        ImGui.TextUnformatted(txt);
    }
}

class AIMigrationNotice : ChangelogNotice
{
    public override Version Since => new(0, 0, 0, 289);

    public override void Draw()
    {
        var link = "https://github.com/awgil/ffxiv_bossmod/wiki/AI-Migration-guide";
        ImGui.TextUnformatted("AI is dead, long live AI!");
        Bullet("AI feature is now deprecated and will be removed in one of the future versions.");
        Bullet("The replacement is simple and much more flexible and powerful.");
        Bullet($"See wiki ({link}) for details.");
        if (ImGui.Button("Open wiki"))
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(link) { UseShellExecute = true });
            }
            catch (Exception e)
            {
                Service.Log($"Error opening link: {e}");
            }
        }
    }
}

class MultiPresetNotice : ChangelogNotice
{
    public override Version Since => new(0, 2, 3, 0);

    public override void Draw()
    {
        ImGui.TextUnformatted("You can now enable multiple presets at once.");
        Bullet("A new built-in preset has been added - VBM AI. This provides the same functionality as the legacy AI feature. It will try to dodge AOEs and automatically target enemies.");
        Bullet("The existing /vbm ar commands have unchanged behavior. For example, /vbm ar set <preset> will enable the given preset and disable all others. To use multi-preset functionality, you can use the new subcommands 'activate', 'deactivate', and 'togglemulti'.");
    }
}

class DashSafetyNotice : ChangelogNotice
{
    public override Version Since => new(0, 2, 5, 1);

    public override void Draw()
    {
        ImGui.TextUnformatted($"The option \"Try to prevent dashing into AOEs\" is now enabled by default. You can disable it in Settings -> Action Tweaks.");
    }
}

class AIMigrationNotice2 : ChangelogNotice
{
    public override Version Since => new(7, 5, 0, 22);

    public override void Draw()
    {
        var link = "https://github.com/awgil/ffxiv_bossmod/wiki/AI-Migration-guide";
        ImGui.TextUnformatted("Legacy AI has been replaced by VBM AI.");
        Bullet("If you're a legacy AI user, you don't need to do anything! The existing AI interface has been retained for compatibility.");
        Bullet($"For more information, see {link}.");
        if (ImGui.Button("Open wiki"))
        {
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(link) { UseShellExecute = true });
            }
            catch (Exception e)
            {
                Service.Log($"Error opening link: {e}");
            }
        }
    }
}

class SmartRotationNotice : ChangelogNotice
{
    public override Version Since => new(7, 5, 0, 22);

    public override void Draw()
    {
        using (ImRaii.PushFont(Service.UiBuilder.FontMono))
            ImGui.TextUnformatted("Smart character orientation");
        ImGui.SameLine();
        ImGui.TextUnformatted("has been changed to be enabled by default. You can disable it in Settings -> Action Tweaks.");
    }
}

class ArenaScaleNotice : ChangelogNotice
{
    public override Version Since => new(7, 5, 1, 10);

    readonly BossModuleConfig _bmc = Service.Config.Get<BossModuleConfig>();
    bool _adjusted;

    public override void Draw()
    {
        var scale = ImGuiHelpers.GlobalScale;
        ImGui.TextUnformatted("The VBM radar now respects your global Dalamud UI scale.");
        if (scale == 1)
        {
            ImGui.TextUnformatted("You're using a global scale of 100%, so this won't change anything.");
        }
        else if (_adjusted)
        {
            ImGui.Text("Settings have been saved.");
        }
        else
        {
            ImGui.TextUnformatted($"Your saved radar scale was {_bmc.ArenaScale:f2}, which is now {_bmc.ArenaScale * scale:f2} when global scaling is applied.");
            ImGui.TextUnformatted($"For the radar to be the same size as it was before this update, you should set it to {_bmc.ArenaScale / scale:f2}.");
            if (ImGui.Button("Set it for me"))
            {
                _bmc.ArenaScale /= scale;
                _bmc.Modified.Fire();
                _adjusted = true;
            }
        }
    }
}

class MacroNotice : ChangelogNotice
{
    public override Version Since => new(7, 5, 1, 28);

    public override void Draw()
    {
        ImGui.Text("You can now use");
        ImGui.SameLine();
        using (ImRaii.PushFont(Service.UiBuilder.FontMono))
            ImGui.Text("/vbm macro");
        ImGui.SameLine();
        ImGui.Text("in your macros to enable custom queueing for the duration of the macro.");
    }
}

class DtrNotice : ChangelogNotice
{
    public override Version Since => new(7, 5, 6, 22);

    public override void Draw()
    {
        ImGui.TextUnformatted("The server info bar settings have been moved. They now have their own separate section in the Settings tab.");
        ImGui.TextUnformatted("You can now configure individual presets to be shown in the info bar. Once configured, clicking on the preset name will turn it on and off, and right clicking on it will open a context menu with more options.");
    }
}

public class ConfigChangelogWindow : UIWindow
{
    public Version PreviousVersion
    {
        get;
        private set
        {
            field = value;
            _versionText = value.ToString();
            CalculateStuff();
        }
    }
    private readonly List<VersionedField> Fields = [];
    private readonly List<ChangelogNotice> Notices = [];

    private int StuffCount => Fields.Count + Notices.Count;

    string _versionText = "";
    string _versionErr = "";

    public ConfigChangelogWindow() : base("VBM Changelog", false, new(400, 300))
    {
        PreviousVersion = Service.Config.PreviousAssemblyVersion;
        IsOpen = StuffCount > 0;
    }

    void CalculateStuff()
    {
        Fields.Clear();
        Notices.Clear();
        Fields.AddRange(GetAllFields().Where(f => ShouldShow(f.AddedVersion)));
        Notices.AddRange(GetNotices().Where(f => ShouldShow(f.Since)));
    }

    // changes that are newer than installed version only exist in dev builds; they would be shown again on every reload, since they never become older than previous version
    bool ShouldShow(Version since) => since > PreviousVersion && since <= Service.Config.AssemblyVersion;

    public override void Draw()
    {
        ImGui.AlignTextToFramePadding();
        ImGui.Text("Show changes since:");
        ImGui.SameLine();
        ImGui.SetNextItemWidth(100 * ImGuiHelpers.GlobalScale);
        if (ImGui.InputText("###changes", ref _versionText))
        {
            if (Version.TryParse(_versionText, out var res))
            {
                PreviousVersion = res;
                _versionErr = "";
            }
            else
                _versionErr = "Please enter a version number (2-4 numbers separated by dots).";
        }
        ImGui.SameLine();
        if (ImGui.Button("Show everything"))
            PreviousVersion = new(0, 0, 0, 0);

        if (_versionErr.Length > 0)
            ImGui.Text(_versionErr);

        ImGui.Separator();

        using var _ = ImRaii.TextWrapPos(0);

        Action? postIteration = null;

        foreach (var n in Notices)
        {
            using var id = ImRaii.PushId($"notice{n.GetType()}");
            n.Draw();
            if (ImGui.Button("OK"))
                postIteration += () => Acknowledge(n);

            ImGui.Separator();
        }

        foreach (var group in Fields.GroupBy(f => f.Node.GetType()))
        {
            ImGui.TextUnformatted(group.Key.GetCustomAttribute<ConfigDisplayAttribute>()?.Name ?? "");
            foreach (var f in group)
            {
                using var id = ImRaii.PushId($"changelog{f.FieldKey}");

                var disp = f.FieldInfo.GetCustomAttribute<PropertyDisplayAttribute>();

                ImGui.AlignTextToFramePadding();
                ImGui.Bullet();
                if (!string.IsNullOrEmpty(disp?.Tooltip))
                    UIMisc.HelpMarker(disp.Tooltip);
                ImGui.SameLine();
                ImGui.TextUnformatted(disp?.Label ?? "unknown");
                ImGui.SameLine();
                if (ImGui.Button("Enable"))
                    postIteration += () => SetOption(f, true);
                ImGui.SameLine();
                if (ImGui.Button("Disable"))
                    postIteration += () => SetOption(f, false);
            }
        }

        if (StuffCount == 0)
            ImGui.TextUnformatted($"No changes since {PreviousVersion}.");

        postIteration?.Invoke();
    }

    private void Acknowledge(ChangelogNotice n)
    {
        Notices.Remove(n);
        if (StuffCount == 0)
            IsOpen = false;
    }

    private void SetOption(VersionedField field, bool value)
    {
        field.FieldInfo.SetValue(field.Node, value);
        Fields.Remove(field);
        if (StuffCount == 0)
            IsOpen = false;
    }

    private static IEnumerable<VersionedField> GetAllFields()
    {
        foreach (var n in Service.Config.Nodes)
        {
            var sinceNode = n.GetCustomAttribute<ConfigDisplayAttribute>()?.Since;

            foreach (var f in n.GetFields())
            {
                // i don't feel like supporting non bool fields
                if (f.FieldType != typeof(bool))
                    continue;

                if (sinceNode != null)
                    yield return new(Service.Config.Get<ConfigNode>(n), f, Version.Parse(sinceNode));
                else if (f.GetCustomAttribute<PropertyDisplayAttribute>()?.Since is string sinceVersion)
                    yield return new(Service.Config.Get<ConfigNode>(n), f, Version.Parse(sinceVersion));
            }
        }
    }

    private static IEnumerable<ChangelogNotice> GetNotices()
    {
        foreach (var t in Utils.GetDerivedTypes<ChangelogNotice>(Assembly.GetExecutingAssembly()).Where(t => !t.IsAbstract))
        {
            var inst = Activator.CreateInstance(t);
            if (inst != null)
                yield return (ChangelogNotice)inst;
        }
    }
}
