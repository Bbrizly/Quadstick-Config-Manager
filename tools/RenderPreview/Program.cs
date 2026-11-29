using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Styling;
using Avalonia.Threading;
using Avalonia.VisualTree;
using QuadStick.App;
using QuadStick.Format;
using SkiaSharp;

// Renders MainWindow to PNGs for docs, and the appearance gallery beside them,
// so a change to Style.cs or Palette.cs can be looked at in both themes without
// launching anything. Usage: RenderPreview [out-dir] [corpus-dir] [map-event]
//
// map-event is one line of agent output, the map event of a real run. Given
// one, the walkthrough is drawn from it at every step, because a guide that
// looks fine with three rows can be unusable with fifty.

// Flags are not positions: "RenderPreview out --pseudo" used to read --pseudo
// as the corpus folder and die halfway through the run looking for a profile
// inside it. --lang's value is skipped for the same reason.
var positional = new List<string>();
for (int i = 0; i < args.Length; i++)
{
    if (!args[i].StartsWith("--", StringComparison.Ordinal)) { positional.Add(args[i]); continue; }
    if (args[i] == "--lang") i++;
}
var outDir = positional.Count > 0 ? positional[0] : "/tmp/qscm-renders";
var corpus = positional.Count > 1 ? positional[1] : "tests/QuadStick.Format.Tests/corpus";
var mapEvent = positional.Count > 2 && File.Exists(positional[2]) ? File.ReadAllText(positional[2]) : null;
Directory.CreateDirectory(outDir);

// Screenshots are the app as it ships, not as this machine has it. Reading the
// real settings file put whatever model, theme and card style this developer
// last chose into the docs: every device-view shot went out saying "Not on
// model" because a Singleton was picked here months ago.
var langAt = Array.IndexOf(args, "--lang");
// --pseudo is a language like any other here. It used to Apply its own tag a
// few lines below and then have Localization.Apply(lang) put the machine's
// language straight back, so every "pseudo" shot came out in English and the
// check this exists for has been passing on nothing.
var lang = args.Contains("--pseudo") ? "qps-ploc"
    : langAt >= 0 && langAt + 1 < args.Length ? args[langAt + 1] : Localization.FollowSystem;

var cfgDir = Directory.CreateTempSubdirectory("qscm-cfg-").FullName;
Settings.PathOverride = Path.Combine(cfgDir, "settings.json");
Settings.Save(new AppSettings { TutorialSeen = true, RememberWindow = false, Language = lang });
// Same reason, for the other folder this machine has of its own: a draft left
// behind by a crash months ago put a red "unsaved work was recovered" banner
// across the middle of the Home screenshot that shipped in the README.
CrashGuard.RescueDirOverride = Path.Combine(cfgDir, "rescue");

// A prefs.csv shaped like the one a QuadStick ships with: a handful of the
// settings written down, the rest left to the device's own defaults.
// One button held, so the shot shows the line that answers "did my sip
// register?" rather than the resting one.
int[] PressedForShot() => new[] { 2 };

const string SamplePrefs =
    "Preferences\nprefs.csv\nPreference,Value,Units,Description\n"
    + "joystick_deflection_minimum,8,,\n"
    + "joystick_deflection_maximum,25,,\n"
    + "joystick_D_Pad_inner,25,,\n"
    + "joystick_D_Pad_outer,80,,\n"
    + "sip_puff_threshold_soft,8,,\n"
    + "sip_puff_threshold,40,,\n"
    + "sip_puff_maximum,70,,\n"
    + "sip_puff_delay_soft,1300,,\n"
    + "lip_position_minimum,8,,\n"
    + "lip_position_maximum,35,,\n"
    + "mouse_speed,100,,\n"
    + "volume,40,,\n"
    + "brightness,75,,\n";

// --lang <tag> draws it in a shipped language. The store shots need one set
// per language, and Arabic is the one that has to be looked at rather than
// asserted: the window mirrors and the device photo must not follow it.
// Relocalize as well as Apply: the preference catalog is translated as data
// rather than as resources, and without this the pseudo pass drew all sixty
// one setting labels in plain English, which is the half of that screen the
// check exists to look at.
Localization.Apply(lang);
Localization.Relocalize();

// A library that looks like somebody's. Real community workbooks, under the
// names their games have, so every card carries real modes and real counts:
// two files called "gta" and "rocket-league" is what a fixture looks like.
var lib = Directory.CreateTempSubdirectory("qscm-lib-").FullName;
var shelf = new (string Book, string Name, int DaysAgo)[]
{
    ("Forza-Horizon-4", "Forza Horizon 4", 1),
    ("Apex", "Apex Legends", 3),
    ("Starfield", "Starfield", 8),
    ("Valheim", "Valheim", 14),
    ("Sea-of-Thieves", "Sea of Thieves", 26),
    ("Zelda-Breath-of-the-Wild", "Zelda Breath of the Wild", 40),
};
// Fixed, so two runs of this tool produce the same picture.
var today = new DateTime(2026, 8, 25, 11, 0, 0, DateTimeKind.Local);
var books = args.Length > 3 ? args[3] : "agent/corpus/silas";
foreach (var (book, name, daysAgo) in shelf)
{
    var src = Path.Combine(books, book + ".xlsx");
    if (!File.Exists(src)) continue;
    var to = Path.Combine(lib, name + ".csv");
    using (var stream = File.OpenRead(src)) File.WriteAllText(to, Xlsx.ToCsv(stream));
    File.SetLastWriteTime(to, today.AddDays(-daysAgo));
}
// Nothing on the shelf means no workbooks on this machine. Still render, so a
// checkout without the corpus can look at the chrome.
if (Directory.GetFiles(lib, "*.csv").Length == 0)
    File.Copy(Path.Combine(corpus, "gta-mode1.csv"), Path.Combine(lib, "GTA.csv"));
MainWindow.LibraryDir = lib;
// Six real modes and one honest warning, which is what a profile somebody
// actually plays looks like. Nothing in the community corpus validates
// perfectly clean, and a screenshot should not pretend otherwise.
var hero = Directory.GetFiles(lib, "Forza Horizon 4.csv").FirstOrDefault()
        ?? Directory.GetFiles(lib, "*.csv").First();

Environment.SetEnvironmentVariable("QSCM_TELEMETRY", "0");   // screenshots never send

// One question and one approval, shaped as agent/run.py emits them, so the two
// screens a person actually decides something on are rendered too.
const string Ask = """
    {"event":"question","id":"q1","output":"left_joy_up",
     "question":"Walking forward: tilt the joystick, or a puff that keeps you going?",
     "options":[{"inputs":["up"],"function":"normal","label":"Tilt the mouthpiece forward"},
                {"inputs":["mp_center_puff"],"function":"toggle","label":"Puff on the centre hole, press once"}]}
    """;
// The list they decide over, with the two ways of declining on it: a tick per
// row, and a box to say what is wrong in their own words.
const string Settled = """
    {"event":"confirm","id":"c1","profile":"/tmp/elden-ring.csv","canSay":true,
     "rows":[{"output":"left_joy_up","action":"Move character forward","inputs":["up"],
              "function":"normal","why":"you answered the question about this control"},
             {"output":"kb_left_shift","action":"Sprint","inputs":["mp_triple_puff"],
              "function":"delay_on 500 16000","why":"24 of 46 of the published profiles do this (52%); nearest example Apex Legends, mode 'Gameplay', row 19"},
             {"output":"kb_space","action":"Jump","inputs":["lip"],"function":"normal",
              "why":"every platformer in the corpus does this"},
             {"output":"kb_c","action":"Crouch","inputs":["mp_left_sip"],"function":"toggle",
              "why":"a guess across games, not something his own profiles settle"}],
     "open":[{"output":"kb_v","question":"Melee: hold it, or press once?"}],
     "untouched":["kb_f"]}
    """;

AppBuilder.Configure<App>()
    .UseSkia()
    .UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false })
    .SetupWithoutStarting();

// The set the README and the site use, named the way they are named there, so
// refreshing them is a render and a copy rather than a guess about which of
// forty renders was which one. Both themes, because both pages swap on the
// reader's. Wider than the old 1180: the panel beside the device view lost its
// mapping count off the right edge at that width.
if (args.Contains("--docs"))
{
    const int W = 1440, H = 900;
    // Home is taller than the rest on purpose. With a QuadStick plugged in it
    // carries the device's own files above the library, and a shot that cuts
    // the library in half is missing the thing it is there to show.
    const int HomeH = 1280;

    // Light rows this profile really has. A hard-coded output token lights
    // nothing the moment the hero profile changes, and a shot of the feature
    // with the feature not visible is worse than no shot.
    HashSet<string> LitRows(ProfileFile f)
    {
        var lit = new HashSet<string>(StringComparer.Ordinal);
        for (int row = 0; row < 60 && lit.Count < 3; row++)
        {
            var output = f.GetCell(row, 0).Trim();
            if (output.Length == 0 || f.GetCell(row, 2).Trim().Length == 0) continue;
            if (!Vocab.AllOutputs.Contains(output, StringComparer.Ordinal)) continue;
            lit.Add(output);
        }
        return lit;
    }

    foreach (var (suffix, variant) in new[] { ("", ThemeVariant.Light), ("-dark", ThemeVariant.Dark) })
    {
        Application.Current!.RequestedThemeVariant = variant;
        // Fresh settings per theme: opening a profile below files it under
        // recents, and the second pass would otherwise show a Home the first
        // one did not.
        Settings.Save(new AppSettings { TutorialSeen = true, RememberWindow = false, Language = lang });

        CaptureSized($"screenshot-home{suffix}", W, HomeH, _ => { });

        CaptureSized($"screenshot-device-view{suffix}", W, H, w =>
        {
            w.OpenPathForPreview(hero);
            w.SelectZoneForPreview("joystick");
        });

        // A different profile from the hero on purpose, one whose first screen
        // is bound rather than a column of "pick an input", since that is what
        // the row view is for.
        CaptureSized($"screenshot-editor{suffix}", W, H, w =>
        {
            var dense = Path.Combine(lib, "Apex Legends.csv");
            w.OpenPathForPreview(File.Exists(dense) ? dense : hero);
            w.SetDeviceViewForPreview(false);
        });

        // One of each, because the two are not treated the same: a word where
        // a device setting's number goes is an error and blocks the install,
        // an input name the device does not know is a warning and does not.
        CaptureSized($"screenshot-errors{suffix}", W, H, w =>
        {
            var f = ProfileFile.Load(File.ReadAllText(hero));
            f.SetCell(4, 0, "mouse_speed");
            f.SetCell(4, 2, "fast");
            f.SetCell(5, 2, "left_sip");
            w.LoadProfile(f);
            w.SetDeviceViewForPreview(false);
            w.ShowProblemsForPreview();
        });

        CaptureSized($"screenshot-device-settings{suffix}", W, H, w =>
            w.ShowDeviceSettingsForPreview(SamplePrefs, category: "Sip and puff"));

        // A row lit while the device is sending it, driven by the same seam the
        // row-lighting tests use. No stick in the room, the real UI state.
        CaptureSized($"screenshot-live{suffix}", W, H, w =>
        {
            var f = ProfileFile.Load(File.ReadAllText(hero));
            w.LoadProfile(f);
            w.SetDeviceViewForPreview(false);
            w.ShowLiveInputForPreview(new LiveState(
                0, -0.6, Array.Empty<int>(), "QuadStick", LitRows(f), true));
        });
    }

    // The site shows the light shots as WebP, so they come out of this same run.
    // The README keeps the PNGs.
    foreach (var png in Directory.GetFiles(outDir, "screenshot-*.png"))
        if (!png.EndsWith("-dark.png", StringComparison.Ordinal)) WriteWebp(png);

    Console.WriteLine("docs set written");
    return;
}

// The set that goes with a release announcement, all at 1920x1080 so they sit
// in a row without one of them being half the size of its neighbours. Light
// theme: these get posted somewhere with a dark background, and a dark
// screenshot on a dark page loses its own edges.
if (args.Contains("--post"))
{
    Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
    Settings.Save(new AppSettings { TutorialSeen = true, RememberWindow = false, Language = lang });

    const int W = 1920, H = 1080;

    string PostPrefs(string file, int emulation) => string.Join("\n", new[]
    {
        "Profile Name,,Gameplay", file, "Outputs,Function,usb",
        "kb_space,normal,lip", "", "Preferences", "",
        "Preference,Value,Units,Description",
        $"enable_DS3_emulation,{emulation}",
        "sip_puff_threshold,60", "titan_two,1", "enable_usb_a_host,1",
    });
    const string PostFuncs = """
        Profile Name,,Gameplay
        mygame.csv
        Outputs,Function,usb
        kb_space,tap 500 100,lip
        kb_left_shift,delay_on 500 1,mp_triple_puff
        mouse_left_button,greater_than 60,mp_left_sip
        """;

    CaptureSized("post-01-home", W, H, _ => { });

    CaptureSized("post-02-device-settings", W, H, w =>
        w.ShowDeviceSettingsForPreview(SamplePrefs, category: "Sip and puff"));

    CaptureSized("post-03-joystick-live", W, H, w =>
    {
        w.ShowDeviceSettingsForPreview(SamplePrefs, category: "Joystick");
        w.ShowLiveInputForPreview(new LiveState(0.42, -0.30, PressedForShot(), "QuadStick",
            new HashSet<string>(), true));
    });

    CaptureSized("post-04-back-panel", W, H, w =>
    {
        w.LoadProfile(ProfileFile.NewFromTemplate("mygame.csv"));
        w.SelectZoneForPreview("jacks");
    });

    CaptureSized("post-05-rear-joystick", W, H, w =>
    {
        w.LoadProfile(ProfileFile.NewFromTemplate("mygame.csv"));
        w.SelectZoneForPreview("other");
    });

    // Device view with the stick being used: the callout rows whose action is
    // going out light on the diagram, next to the part that sends them.
    CaptureSized("post-06-device-view", W, H, w =>
    {
        var f = ProfileFile.Load(File.ReadAllText(hero));
        var lit = new HashSet<string>(StringComparer.Ordinal);
        for (int row = 0; row < 60 && lit.Count < 3; row++)
        {
            var output = f.GetCell(row, 0).Trim();
            if (output.Length == 0 || f.GetCell(row, 2).Trim().Length == 0) continue;
            if (!Vocab.AllOutputs.Contains(output, StringComparer.Ordinal)) continue;
            lit.Add(output);
        }
        w.LoadProfile(f);
        w.SetDeviceViewForPreview(true);
        w.SelectZoneForPreview("side");
        w.ShowLiveInputForPreview(new LiveState(0, -0.6, Array.Empty<int>(), "QuadStick", lit, true));
    });

    // A row lit while the device is sending it, driven by the same seam the
    // row-lighting tests use. No stick in the room, the real UI state.
    CaptureSized("post-07-row-lighting", W, H, w =>
    {
        // Light rows this profile actually has. A hard-coded output token lights
        // nothing the moment the hero profile changes, and a shot of the feature
        // with the feature not visible is worse than no shot.
        var f = ProfileFile.Load(File.ReadAllText(hero));
        var lit = new HashSet<string>(StringComparer.Ordinal);
        for (int row = 0; row < 60 && lit.Count < 3; row++)
        {
            var output = f.GetCell(row, 0).Trim();
            if (output.Length == 0 || f.GetCell(row, 2).Trim().Length == 0) continue;
            if (!Vocab.AllOutputs.Contains(output, StringComparer.Ordinal)) continue;
            lit.Add(output);
        }
        w.LoadProfile(f);
        w.SetDeviceViewForPreview(false);
        w.ShowLiveInputForPreview(new LiveState(0, -0.6, Array.Empty<int>(), "QuadStick", lit, true));
    });

    CaptureSized("post-08-import-review", W, H, w =>
    {
        var f = ProfileFile.Load(File.ReadAllText(hero));
        f.SetCell(4, 0, "mouse_speed");
        f.SetCell(4, 2, "fast");
        f.SetCell(5, 2, "left_sip");
        w.LoadProfile(f);
        w.SetDeviceViewForPreview(false);
        w.ShowProblemsForPreview();
    });

    CaptureSized("post-09-emulation-blocked", W, H, w =>
    {
        var f = ProfileFile.Load(PostPrefs("default.csv", 5));
        w.LoadProfile(f);
        w.SetDeviceViewForPreview(false);
        w.SelectSheetForPreview(f.Document.Sheets.ToList()
            .FindIndex(x => x.Type == SheetType.Preferences));
        w.ShowProblemsForPreview();
    });

    CaptureSized("post-10-function-numbers", W, H, w =>
    {
        w.LoadProfile(ProfileFile.Load(PostFuncs));
        w.SelectZoneForPreview("lip");
    });

    Console.WriteLine("post set written");
    return;
}

// --models draws the device view once per QuadStick, which is the only way to
// see that each model got its own photo and that its callouts sit where the
// device actually has parts. A wrong hotspot reads as fine in a test and is
// obvious here.
if (args.Contains("--visuals"))
{
    foreach (var style in new[] { ControllerPromptStyle.Playstation, ControllerPromptStyle.Xbox })
    {
        var sheet = new WrapPanel { Width = 900 };
        foreach (var token in new[]
        {
            "dpad_N","dpad_NE","dpad_E","dpad_SE","dpad_S","dpad_SW","dpad_W","dpad_NW",
            "x","circle","square","triangle",
            "left_stick","right_stick","left_3","right_3",
            "left_1","right_1","left_2","right_2",
            "left_bumper","right_bumper","left_trigger","right_trigger",
            "left_joy_up","left_joy_left","right_joy_left","right_joy_down",
            "kb_a","kb_space","decrement_mode",
        })
        {
            var cell = new StackPanel { Width = 110, Margin = new Thickness(6) };
            cell.Children.Add(OutputVisuals.Render(OutputVisuals.For(token, null, style),
                includeLabel: false));
            cell.Children.Add(new TextBlock { Text = token, FontSize = 11 });
            sheet.Children.Add(cell);
        }
        var win = new Window { Width = 940, Height = 620, Content = sheet };
        CaptureWindow($"visuals-{style}", win);
    }
    Console.WriteLine("visuals written");
    return;
}

// --live draws the editor with the QuadStick sending something, which is the
// only way to see the lit row against the row beside it. A headless test can
// count the dots but cannot say whether the dot lands on the row number or
// whether the tint survives the theme.
if (args.Contains("--live"))
{
    const string Profile =
        "Profile Name,,Solo\n" + "game.csv\n" + "Outputs,Function,usb\n" +
        "square,normal,lip\n" + "circle,normal,right_sip\n" +
        "square,normal,hard_puff\n" + "triangle,tap 200,mp_center_puff\n" +
        "left_joy_up,normal,js_up\n" + "kb_a,normal,soft_sip\n";
    var sending = new LiveState(0, -0.6, Array.Empty<int>(), "QuadStick",
        new HashSet<string> { "square", "left_joy_up" }, true);

    foreach (var theme in new[] { ThemeVariant.Light, ThemeVariant.Dark })
    {
        Application.Current!.RequestedThemeVariant = theme;
        Capture($"live-list-{theme}", w =>
        {
            w.Width = 1400; w.Height = 800;
            w.LoadProfile(ProfileFile.Load(Profile));
            w.SetDeviceViewForPreview(false);
            w.UpdateLayout();
            w.ShowLiveInputForPreview(sending);
            w.UpdateLayout();
        });
        Capture($"live-device-{theme}", w =>
        {
            w.Width = 1400; w.Height = 800;
            w.LoadProfile(ProfileFile.Load(Profile));
            w.SetDeviceViewForPreview(true);
            w.SelectZoneForPreview("lip");
            w.UpdateLayout();
            w.ShowLiveInputForPreview(sending);
            w.UpdateLayout();
        });
    }
    Console.WriteLine("live written");
    return;
}

if (args.Contains("--models"))
{
    for (int i = 0; i < 3; i++)
    {
        int model = i;
        Capture($"model-{model}", w =>
        {
            w.Width = 1500;
            w.Height = 1000;
            w.LoadProfile(ProfileFile.NewFromTemplate("mygame.csv"));
            w.SetModelForPreview(model);
            w.SetDeviceViewForPreview(true);
            w.UpdateLayout();
        });
    }
}

// The set for Drew: one shot per thing he asked for, named after his own
// numbering, so a reply to his email can point at a picture instead of
// describing a screen. Light theme only, since these go in an email.
// Drew's November notes: the joystick page's free list and its plus.
if (args.Contains("--drew4"))
{
    Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
    Settings.Save(new AppSettings { TutorialSeen = true, RememberWindow = false, DeviceCards = false, Language = lang });

    // Up already mapped, then one press of the plus: a second box on down,
    // with the four directions leading what is still free.
    Capture("1-joystick-plus", w =>
    {
        w.Height = 1000;
        w.LoadProfile(ProfileFile.Load("Profile Name,,Gameplay\nmygame.csv\nOutputs,Function,usb\nleft_joy_up,normal,up\n"));
        w.SetDeviceViewForPreview(true);
        w.SelectZoneForPreview("joystick");
        Dispatcher.UIThread.RunJobs();
        w.UpdateLayout();
        w.GetVisualDescendants().OfType<Button>().First(b =>
                (AutomationProperties.GetName(b) ?? "").StartsWith("Add a new mapping", StringComparison.Ordinal))
            .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
    });

    // Nothing mapped, so the free list sits at the top of the panel.
    Capture("2-joystick-free-list", w =>
    {
        w.Height = 1000;
        w.LoadProfile(ProfileFile.Load("Profile Name,,Gameplay\nmygame.csv\nOutputs,Function,usb\n"));
        w.SetDeviceViewForPreview(true);
        w.SelectZoneForPreview("joystick");
    });

    Console.WriteLine($"Drew's fourth set written to {outDir}");
    return;
}

// Drew's note of 2026-11-29: through a Mayflash adapter the face buttons
// land by position, so the Words switch has a Switch style that says so.
if (args.Contains("--drew5"))
{
    Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
    Settings.Save(new AppSettings { TutorialSeen = true, RememberWindow = false, DeviceCards = false, Language = lang });

    const string Faces = "Profile Name,,Gameplay\nmygame.csv\nOutputs,Function,usb\n"
        + "A,normal,mp_center_sip\nB,normal,mp_center_puff\nX,normal,mp_center_sip_soft\n"
        + "Y,normal,mp_center_puff_soft\nleft_trigger,normal,mp_left_sip\n";

    void SwitchWords(MainWindow w)
    {
        w.Height = 1000;
        w.LoadProfile(ProfileFile.Load(Faces));
        w.SelectZoneForPreview("mp_center");
        w.CycleLabelStyleForPreview(); // plain English -> Xbox
        w.CycleLabelStyleForPreview(); // Xbox -> Switch
        Dispatcher.UIThread.RunJobs();
        w.UpdateLayout();
    }

    Capture("1-switch-names", SwitchWords);

    // The picker on the Switch group: one entry per button, each saying the
    // Xbox name the file gets.
    Capture("2-switch-picker", w =>
    {
        SwitchWords(w);
        var press = w.GetVisualDescendants().OfType<Button>().First(b =>
            (AutomationProperties.GetName(b) ?? "").StartsWith("Game button pressed by", StringComparison.Ordinal));
        press.Flyout!.ShowAt(press);
        Dispatcher.UIThread.RunJobs();
        var panel = (Control)((Flyout)press.Flyout!).Content!;
        void Tap(string prefix) => panel.GetVisualDescendants().OfType<Button>()
            .First(b => (AutomationProperties.GetName(b) ?? "").StartsWith(prefix, StringComparison.Ordinal))
            .RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Tap("Controller");
        Dispatcher.UIThread.RunJobs();
        Tap(QuadStick.App.Strings.Outputs_SwitchButtons);
        Dispatcher.UIThread.RunJobs();
    });

    Console.WriteLine($"Drew's fifth set written to {outDir}");
    return;
}

// The September round of Drew Redepenning's review: less on each settings
// group, plainer words, and a picture that follows what is picked on the left.
if (args.Contains("--drew3"))
{
    Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
    Settings.Save(new AppSettings { TutorialSeen = true, RememberWindow = false, DeviceCards = false, Language = lang });

    // Two outputs on one sip is Drew's own example of a combo, and the lip row
    // takes numbers so the parameter line has something to say.
    const string Combo = "Profile Name,,Gameplay\nmygame.csv\nOutputs,Function,usb\n"
        + "x,normal,mp_center_sip\ncircle,normal,mp_center_sip\nkb_space,tap 500 1,lip\n";

    Capture("1-combo-in-one-box", w =>
    {
        w.Height = 1000;
        w.LoadProfile(ProfileFile.Load(Combo));
        w.SelectZoneForPreview("mp_center");
    });

    Capture("2-parameter-wording", w =>
    {
        w.Height = 1000;
        w.LoadProfile(ProfileFile.Load(Combo));
        w.SelectZoneForPreview("lip");
    });

    Console.WriteLine($"Drew's third set written to {outDir}");
    return;
}

if (args.Contains("--drew2"))
{
    Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
    Settings.Save(new AppSettings { TutorialSeen = true, RememberWindow = false, DeviceCards = false, Language = lang });

    // A device that has had a few advanced settings touched, so one shot can
    // show the fold opening itself rather than only the tidy case.
    const string Touched = SamplePrefs + "deflection_multiplier_up,140,,\n";

    Capture("1-joystick", w =>
    {
        w.Height = 900;
        w.ShowDeviceSettingsForPreview(SamplePrefs, category: "Joystick");
    });

    Capture("1b-joystick-open", w =>
    {
        w.Height = 1250;
        w.ShowDeviceSettingsForPreview(Touched, category: "Joystick");
    });

    Capture("2-sip-and-puff", w =>
    {
        w.Height = 900;
        w.ShowDeviceSettingsForPreview(SamplePrefs, category: "Sip and puff");
    });

    Capture("3-bluetooth", w =>
    {
        w.Height = 900;
        w.ShowDeviceSettingsForPreview(SamplePrefs, category: "Bluetooth");
    });

    Capture("4-usb", w =>
    {
        w.Height = 900;
        w.ShowDeviceSettingsForPreview(
            SamplePrefs + "enable_DS3_emulation,0,,\n", category: "USB and compatibility");
    });

    // The lip row takes numbers, because 8-functions is the shot Drew read the
    // parameter wording off and a function with no numbers shows none of it.
    const string Combos = "Profile Name,,Gameplay\nmygame.csv\nOutputs,Function,usb\n"
        + "x,normal,mp_left_center_sip\nkb_space,tap 500 1,lip\ncircle,normal,digital_in_8\n";

    Capture("5-hole-combos", w =>
    {
        w.Height = 1000;
        w.LoadProfile(ProfileFile.Load(Combos));
        w.SelectZoneForPreview("combo");
    });

    Capture("6-switch-jacks", w =>
    {
        w.Height = 1000;
        w.LoadProfile(ProfileFile.Load(Combos));
        w.SelectZoneForPreview("jacks");
    });

    Capture("7-main-controls", w =>
    {
        w.Height = 1000;
        w.LoadProfile(ProfileFile.Load(Combos));
        w.SelectZoneForPreview("side");
    });

    Capture("8-functions", w =>
    {
        w.Height = 1000;
        w.LoadProfile(ProfileFile.Load(Combos));
        w.SelectZoneForPreview("lip");
    });

    // The picker Drew called ugly. One dropdown, one note, two buttons.
    {
        PreferenceCatalog.TryGet("enable_DS3_emulation", out var emu);
        var (body, combo, _, _) = MainWindow.BuildEmulationPicker(emu!, boots: false);
        combo.SelectedIndex = 4;
        CaptureWindow("9-emulation-picker",
            new Window { SizeToContent = SizeToContent.WidthAndHeight, Content = body });
    }

    Console.WriteLine($"Drew's September set written to {outDir}");
    return;
}

if (args.Contains("--drew"))
{
    Application.Current!.RequestedThemeVariant = ThemeVariant.Light;
    Settings.Save(new AppSettings { TutorialSeen = true, RememberWindow = false, DeviceCards = false, Language = lang });

    // The six settings Drew named, in one Preferences sheet, so the shot shows
    // the controls rather than an empty tab.
    string Prefs(string file, int emulation) => string.Join("\n", new[]
    {
        "Profile Name,,Gameplay", file, "Outputs,Function,usb",
        "kb_space,normal,lip", "", "Preferences", "",
        "Preference,Value,Units,Description",
        $"enable_DS3_emulation,{emulation}",
        "sip_puff_threshold,60",
        "sip_puff_delay_soft,1300",
        "titan_two,1",
        "enable_usb_a_host,1",
        "joystick_deflection_maximum,40",
    });

    int PrefSheetOf(ProfileFile f) =>
        f.Document.Sheets.ToList().FindIndex(x => x.Type == SheetType.Preferences);

    // 1. The device's own settings, on a screen of their own, in plain words
    // and with the names QMP uses for them, so somebody who knows QMP finds a
    // setting by the words they already have. This was a spreadsheet tab when
    // Drew first saw it; it is one of the app's three destinations now.
    Capture("1-device-settings", w =>
        w.ShowDeviceSettingsForPreview(SamplePrefs, category: "Sip and puff"));

    // The same screen for the group Drew asked about by name, with the group
    // list, the picture and the sliders in one shot.
    Capture("1b-device-joystick", w =>
        w.ShowDeviceSettingsForPreview(SamplePrefs, category: "Joystick"));

    // 2. Emulation mode in default.csv, the file the device boots into, set to
    // one of the four that take the drive away. Refused, not warned about.
    Capture("2-emulation-blocked", w =>
    {
        var f = ProfileFile.Load(Prefs("default.csv", 5));
        w.LoadProfile(f);
        w.SetDeviceViewForPreview(false);
        w.SelectSheetForPreview(PrefSheetOf(f));
        w.ShowProblemsForPreview();
    });

    // 3. The back panel: the photo with each socket named and the number a
    // single switch lands on written next to it.
    Capture("3-back-panel", w =>
    {
        w.Height = 1250;   // tall enough for the eight sockets under the picture
        w.LoadProfile(ProfileFile.NewFromTemplate("mygame.csv"));
        w.SelectZoneForPreview("jacks");
    });

    // 3b. A joystick in the rear USB-A port, with its four directions, which
    // had no way into the picker before.
    Capture("3b-rear-joystick", w =>
    {
        w.Height = 1100;
        w.LoadProfile(ProfileFile.NewFromTemplate("mygame.csv"));
        w.SelectZoneForPreview("other");
    });

    // Three rows whose functions take numbers, so the hint under the box has
    // something to explain. Real functions, real shapes: a tap window, a delay
    // that latches, and a threshold in percent.
    string Funcs(string first) => string.Join("\n", new[]
    {
        "Profile Name,,Gameplay", "mygame.csv", "Outputs,Function,usb",
        $"kb_space,{first},lip",
        "kb_left_shift,delay_on 500 1,mp_triple_puff",
        "mouse_left_button,greater_than 60,mp_left_sip",
    });

    // 4. What a function's numbers mean: the range, the unit, and what the
    // device does when the cell leaves the number out.
    Capture("4-function-numbers", w =>
    {
        w.Height = 1000;
        w.LoadProfile(ProfileFile.Load(Funcs("tap 500 100")));
        w.SelectZoneForPreview("lip");
    });

    // 4b. A number past what the device can hold, said out loud rather than
    // quietly corrected. 150 percent is a level no input reaches, so the row
    // never fires; QCM says so and still saves what was typed.
    Capture("4b-out-of-range", w =>
    {
        w.LoadProfile(ProfileFile.Load(Funcs("greater_than 150")));
        w.SetDeviceViewForPreview(false);
        w.ShowProblemsForPreview();
    });

    // 5. USB or Bluetooth, per mode, in the file itself. Three modes with
    // three different answers, since one mode with one dropdown does not show
    // that the setting is per mode.
    const string ThreeModes = """
        Profile Name,,Gameplay,,,,,,,,Comments
        mygame.csv
        Outputs,Function,usb
        kb_space,normal,lip

        Profile Name,,Couch
        mygame.csv
        Outputs,Function,bluetooth
        kb_space,normal,lip

        Profile Name,,Desk and phone
        mygame.csv
        Outputs,Function,both
        kb_space,normal,lip

        Preferences

        Preference,Value,Units,Description
        sip_puff_threshold,60
        """;
    CaptureOwned("5-bluetooth-per-mode", owner =>
    {
        owner.LoadProfile(ProfileFile.Load(ThreeModes));
        return new ModesWindow(owner);
    });

    Console.WriteLine($"Drew's set written to {outDir}");
    return;
}

foreach (var (suffix, variant) in new[] { ("light", ThemeVariant.Light), ("dark", ThemeVariant.Dark) })
{
    Application.Current!.RequestedThemeVariant = variant;
    // Fresh settings per theme: opening a profile below files it under recents,
    // and the second pass would otherwise show a Home the first one did not.
    Settings.Save(new AppSettings { TutorialSeen = true, RememberWindow = false, Language = lang });

// --pseudo draws the whole app in the pseudo language: every label that is
// still plain English is one the move to Strings.resx missed, and every label
// that runs out of its control is a layout that assumed English.
// Relocalize as well as Apply: the preference catalog is translated as data
// rather than as resources, and without this the pseudo pass drew all sixty
// one setting labels in plain English, which is the half of this screen the
// check exists to look at.
if (args.Contains("--pseudo"))
{
    Localization.Apply("qps-ploc");
    Localization.Relocalize();
}

    // The specimen sheet: what you compare against after a token changes.
    // Tall on purpose, or the render stops at the fold and hides the colours.
    CaptureWindow($"{suffix}-0-gallery", new GalleryWindow { Height = 2300 });

    Capture($"{suffix}-1-home", w => w.Height = 900);

    Capture($"{suffix}-1b-settings", w => w.ShowSettingsPage());
    CaptureOwned($"{suffix}-1c-game-setup", owner => new AgentWindow(owner));

    // The whole window as somebody meets it: the walkthrough, then a question
    // asked over the same picture, with the chrome that goes round both.
    if (mapEvent is not null)
    {
        CaptureRun($"{suffix}-1e-run-walk", new[] { mapEvent });
        CaptureRun($"{suffix}-1e2-run-crowded", new[] { mapEvent }, next: 1);
        // The last step, where everything not being bound is said. It carries
        // the most words of any step, so it is the one that has to be looked at.
        CaptureRun($"{suffix}-1e3-run-last", new[] { mapEvent }, next: 9);
        CaptureRun($"{suffix}-1f-run-asking", new[] { mapEvent, Ask }, skipWalk: true);
        CaptureRun($"{suffix}-1g-run-confirm", new[] { mapEvent, Settled }, skipWalk: true);
        // The same card with a row taken off it. A state nobody has looked at
        // is a state nobody has checked, and this is the one where the count,
        // the button and the list all have to agree.
        CaptureRun($"{suffix}-1h-run-declined", new[] { mapEvent, Settled },
                   skipWalk: true, untick: 2);
    }

    if (mapEvent is not null)
        for (int step = 0; step < 12; step++)
        {
            var at = step;
            var guide = AgentWindow.GuideFor(Event(mapEvent));
            var win = new Window
            {
                Width = 1024, Height = 768, Content = guide,
                SystemDecorations = SystemDecorations.None,
            };
            win.Show();
            Dispatcher.UIThread.RunJobs();
            if (!guide.StepForPreview(at)) { win.Close(); break; }
            Dispatcher.UIThread.RunJobs();
            win.UpdateLayout();
            CaptureWindow($"{suffix}-1d-guide-{at:00}", win, shown: true);
        }

    // The shot the README leads with: a real profile, open on the picture of
    // the hardware, with a part picked so the panel beside it is doing its job.
    // "Nothing selected" was half the window on the old one.
    // Tuning the device itself. No machine running this has a QuadStick on it,
    // so the page is drawn from a prefs.csv held in memory and a made-up stick
    // reading: the point of the shot is the picture, the group list and how
    // little of the page is text.
    Capture($"{suffix}-1i-device", w =>
    {
        w.ShowDeviceSettingsForPreview(SamplePrefs, category: "Joystick");
        w.ShowLiveInputForPreview(new LiveState(0.42, -0.30, PressedForShot(), "QuadStick",
            new HashSet<string>(), true));
    });

    // The group somebody opens to tune a mouthpiece, and the same page with
    // nothing plugged in, which is how it looks on most machines.
    Capture($"{suffix}-1i2-device-sip", w =>
        w.ShowDeviceSettingsForPreview(SamplePrefs, category: "Sip and puff"));

    Capture($"{suffix}-1i3-device-unplugged", w =>
        w.ShowDeviceSettingsForPreview(root: null, category: "Sound and lights"));

    // The group with the on/off boxes and the dropdowns in it, and the same
    // page at the narrowest window the app opens to. Sliders are the easy
    // shape; these two are where a settings screen falls over.
    Capture($"{suffix}-1i4-device-usb", w =>
        w.ShowDeviceSettingsForPreview(SamplePrefs, category: "USB and compatibility"));

    Capture($"{suffix}-1i5-device-bluetooth", w =>
        w.ShowDeviceSettingsForPreview(SamplePrefs, category: "Bluetooth"));

    CaptureSized($"{suffix}-1i6-device-narrow", 860, 620, w =>
        w.ShowDeviceSettingsForPreview(SamplePrefs, category: "Sip and puff"));

    Capture($"{suffix}-1j-community", w => w.ShowCommunityPage());

    Capture($"{suffix}-2-editor", w =>
    {
        w.OpenPathForPreview(hero);
        w.SelectZoneForPreview("joystick");
    });

    // Rows: what the file really is, one line per mapping. A different profile
    // from the hero on purpose, one whose first screen is bound rather than a
    // column of "pick an input", since that is what the view is for.
    Capture($"{suffix}-2b-rows", w =>
    {
        w.OpenPathForPreview(Path.Combine(lib, "Apex Legends.csv") is var dense
            && File.Exists(dense) ? dense : hero);
        w.SetDeviceViewForPreview(false);
    });

    Capture($"{suffix}-3-errors", w =>
    {
        var f = ProfileFile.Load(File.ReadAllText(hero));
        // One of each, because the two are not treated the same: a word where
        // a device setting's number goes is an error and blocks the install,
        // an input name the device does not know is a warning and does not.
        f.SetCell(4, 0, "mouse_speed");
        f.SetCell(4, 2, "fast");
        f.SetCell(5, 2, "left_sip");
        w.LoadProfile(f);
        w.SetDeviceViewForPreview(false); // list view shows the bad cells
        w.ShowProblemsForPreview();       // and the plain English fix
    });

    Capture($"{suffix}-4-new-from-template", w =>
        w.LoadProfile(ProfileFile.NewFromTemplate("mygame.csv")));

    Capture($"{suffix}-5-device-view", w =>
    {
        w.LoadProfile(ProfileFile.NewFromTemplate("mygame.csv"));
        w.SelectZoneForPreview("mp_left");
    });

    // The two tight cases: every toolbar control has to stay on screen in both.
    // Scaled is the harsher one, since scale divides the width the layout gets.
    Capture($"{suffix}-8-narrow", w =>
    {
        w.Width = 1000; w.Height = 560; // the smallest the window goes now
        w.LoadProfile(ProfileFile.NewFromTemplate("mygame.csv"));
        w.SetDeviceViewForPreview(false);
    });

    Capture($"{suffix}-9-scaled-200", w =>
    {
        w.ApplyInterfaceScale(200);
        w.LoadProfile(ProfileFile.NewFromTemplate("mygame.csv"));
        w.SetDeviceViewForPreview(false);
    });

    Capture($"{suffix}-7-unused-inputs", w =>
    {
        w.LoadProfile(ProfileFile.NewFromTemplate("mygame.csv"));
        w.SetDeviceViewForPreview(false);
        w.ShowUnusedForPreview();
    });

    Capture($"{suffix}-10-custom-names", w =>
    {
        w.LoadProfile(ProfileFile.Load(File.ReadAllText(Path.Combine(corpus, "gta-mode1.csv"))));
        w.SelectCustomNamesForPreview();
        w.AddRowForPreview();
    });

    // Every secondary window wears the same frame, and this is the busiest one
    // in it: four controls at the end of a row that fixed widths used to push
    // off the edge, and the place a mode is added, renamed, moved and deleted.
    CaptureOwned($"{suffix}-11-modes", owner =>
    {
        owner.LoadProfile(ProfileFile.Load(File.ReadAllText(Path.Combine(corpus, "gta-mode1.csv"))));
        return new ModesWindow(owner);
    });

    Capture($"{suffix}-6-singleton", w =>
    {
        w.LoadProfile(ProfileFile.NewFromTemplate("mygame.csv"));
        w.SetModelForPreview(2); // Singleton
        w.SelectZoneForPreview("mp_center");
    });
}

Console.WriteLine($"Renders written to {outDir}");
return;

/// <summary>The agent window driven by a scripted run, the way a person sees
/// it: type a game, press the button, watch the events land.</summary>
void CaptureRun(string name, IReadOnlyList<string> events, bool skipWalk = false, int next = 0,
                int untick = -1)
{
    var owner = new MainWindow();
    owner.Show();
    Dispatcher.UIThread.RunJobs();

    var run = new Scripted();
    var win = new AgentWindow(owner, root: "/nowhere") { StartWith = _ => run };
    win.Show(owner);
    Dispatcher.UIThread.RunJobs();
    run.Watching = win;

    win.GetVisualDescendants().OfType<TextBox>().First().Text = "Elden Ring";
    Dispatcher.UIThread.RunJobs();
    Click(win, "Set it up");

    foreach (var line in events)
    {
        run.Say(line.ReplaceLineEndings(" "));
        if (skipWalk) { Click(win, "Skip"); skipWalk = false; }
    }
    for (int n = 0; n < next; n++) Click(win, "Next");
    if (untick >= 0)
    {
        // The row ticks carry a binding; the replay checkbox up top carries a
        // string, so this picks the ones on the list being approved.
        var tick = win.GetVisualDescendants().OfType<CheckBox>()
                      .Where(c => c.Content is Control).Skip(untick).FirstOrDefault();
        if (tick is not null) tick.IsChecked = false;
        Dispatcher.UIThread.RunJobs();
    }
    win.UpdateLayout();
    // The window scrolls the transcript on a posted job, which in here runs
    // before the new card has been laid out, so the shot is taken at a scroll
    // position the app never actually sits at. Settled here instead.
    foreach (var scroll in win.GetVisualDescendants().OfType<ScrollViewer>())
        if (AutomationProperties.GetName(scroll) is "What the agent has done so far")
            scroll.ScrollToEnd();
    Dispatcher.UIThread.RunJobs();
    win.UpdateLayout();
    CaptureWindow(name, win, shown: true);
    owner.Close();
    Dispatcher.UIThread.RunJobs();
}

void Click(Window win, string label)
{
    var button = win.GetVisualDescendants().OfType<Button>().FirstOrDefault(b =>
        (b.Content as string ?? string.Join(" ", (b.Content as Control)?
            .GetVisualDescendants().OfType<TextBlock>().Select(t => t.Text) ?? []))
        .Contains(label, StringComparison.OrdinalIgnoreCase));
    button?.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
    Dispatcher.UIThread.RunJobs();
    win.UpdateLayout();
}

AgentEvent Event(string json) => new()
{
    Kind = "map", Raw = json,
    Body = System.Text.Json.JsonDocument.Parse(json).RootElement.Clone(),
};

void Capture(string name, Action<MainWindow> setup)
{
    var win = new MainWindow();
    win.Show();
    Dispatcher.UIThread.RunJobs();
    setup(win);
    CaptureWindow(name, win, shown: true);
}

// The same shot at a window size of its own, for the layouts that only go
// wrong when there is less room than the default.
void CaptureSized(string name, int width, int height, Action<MainWindow> setup)
{
    var win = new MainWindow { Width = width, Height = height };
    win.Show();
    Dispatcher.UIThread.RunJobs();
    setup(win);
    win.UpdateLayout();
    CaptureWindow(name, win, shown: true);
}

void CaptureWindow(string name, Window win, bool shown = false)
{
    if (!shown) { win.Show(); }
    Dispatcher.UIThread.RunJobs();
    // A control's own transition runs on the wall clock, so let it finish
    // before the frame is taken. One immediate tick caught the settings
    // page's fold chevron halfway through its turn, and every settings shot
    // went out with the arrow bent at 45 degrees.
    System.Threading.Thread.Sleep(400);
    Dispatcher.UIThread.RunJobs();
    AvaloniaHeadlessPlatform.ForceRenderTimerTick();
    using var frame = win.CaptureRenderedFrame()
        ?? throw new InvalidOperationException("No frame captured");
    frame.Save(Path.Combine(outDir, name + ".png"));
    win.Close();
    Dispatcher.UIThread.RunJobs();
    Console.WriteLine($"  {name}.png");
}

// Two WebPs beside a PNG: the same size, and half of it for a phone screen.
void WriteWebp(string png)
{
    using var full = SKBitmap.Decode(png);
    using var half = full.Resize(new SKImageInfo(full.Width / 2, full.Height / 2), SKFilterQuality.High);
    Save(full, Path.ChangeExtension(png, ".webp"));
    Save(half, Path.ChangeExtension(png, null) + $"-{half.Width}.webp");
    Console.WriteLine($"  {Path.GetFileNameWithoutExtension(png)}.webp");

    static void Save(SKBitmap bitmap, string path)
    {
        using var data = bitmap.Encode(SKEncodedImageFormat.Webp, 80);
        File.WriteAllBytes(path, data.ToArray());
    }
}

void CaptureOwned(string name, Func<MainWindow, Window> create)
{
    var owner = new MainWindow();
    owner.Show();
    Dispatcher.UIThread.RunJobs();
    var win = create(owner);
    win.Show(owner);
    Dispatcher.UIThread.RunJobs();
    CaptureWindow(name, win, shown: true);
    owner.Close();
    Dispatcher.UIThread.RunJobs();
}

/// <summary>A run whose events this hands over one at a time. No model, no
/// network, no python: the same seam the window's tests drive.</summary>
sealed class Scripted : IAgentRun
{
    public event Action<AgentEvent>? Event;
    // Nothing here ever fails or ends: these exist because the interface
    // has them, and a screenshot run has no failure to report.
#pragma warning disable CS0067
    public event Action<string>? Trouble;
    public event Action<int>? Ended;
#pragma warning restore CS0067

    public Window? Watching { get; set; }

    public void Start() { }

    public void Say(string json)
    {
        var body = System.Text.Json.JsonDocument.Parse(json).RootElement.Clone();
        string Text(string name) => body.TryGetProperty(name, out var v)
            && v.ValueKind == System.Text.Json.JsonValueKind.String ? v.GetString() ?? "" : "";
        Event?.Invoke(new AgentEvent
        {
            Kind = Text("event"), Id = Text("id"), Title = Text("title"),
            Subtitle = Text("subtitle"), Text = Text("text"), State = Text("state"),
            Raw = json, Body = body,
        });
        Dispatcher.UIThread.RunJobs();
        Watching?.UpdateLayout();
    }

    public void Reply(object answer) { }
    public void Dispose() { }
}
