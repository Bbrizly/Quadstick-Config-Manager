using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using QuadStick.App;
using QuadStick.Format;
using Xunit;

namespace QuadStick.App.Tests;

// Drew Redepenning, 2026-11-29: through a Mayflash adapter the face buttons
// land by position, so Xbox A is Switch B and people had to program in
// reverse. Plugged straight in (USB mode 5) the firmware wires them itself,
// and there A stays A (DataFlow.c, the Nintendo Switch branch).
public sealed class SwitchNamesTests : IDisposable
{
    readonly string _wasGrouping = Settings.Load().PickerGrouping;

    public void Dispose()
    {
        var s = Settings.Load();
        s.PickerGrouping = _wasGrouping;
        Settings.Save(s);
    }

    [Theory]
    [InlineData("A", "B", "A")]
    [InlineData("x", "B", "A")]
    [InlineData("B", "A", "B")]
    [InlineData("circle", "A", "B")]
    [InlineData("X", "Y", "Y")]
    [InlineData("square", "Y", "Y")]
    [InlineData("Y", "X", "X")]
    [InlineData("triangle", "X", "X")]
    public void Face_buttons_get_the_letter_the_switch_receives(string token, string adapter, string direct)
    {
        Assert.Equal(adapter, OutputVisuals.SwitchLetter(token, ControllerPromptStyle.SwitchAdapter));
        Assert.Equal(direct, OutputVisuals.SwitchLetter(token, ControllerPromptStyle.SwitchDirect));
        Assert.Equal(string.Format(Strings.Main_SwitchFaceButton, adapter),
            MainWindow.FriendlyToken(token, ControllerPromptStyle.SwitchAdapter));

        // The art is the name on a card, so it has to say the Switch letter too.
        var art = OutputVisuals.For(token, null, ControllerPromptStyle.SwitchAdapter);
        Assert.Equal(adapter, art.Symbol);
        Assert.Null(art.AssetKey);
    }

    [Theory]
    [InlineData("left_bumper", "L")]
    [InlineData("left_1", "L")]
    [InlineData("right_trigger", "ZR")]
    [InlineData("left_2", "ZL")]
    public void Shoulders_use_the_switch_markings(string token, string marking)
    {
        Assert.Equal(string.Format(Strings.Main_SwitchShoulder, marking),
            MainWindow.FriendlyToken(token, ControllerPromptStyle.SwitchAdapter));
        Assert.Equal(marking, OutputVisuals.For(token, null, ControllerPromptStyle.SwitchAdapter).Symbol);
    }

    [Theory]
    [InlineData("back", "Main_SwitchMinus")]
    [InlineData("select", "Main_SwitchMinus")]
    [InlineData("start", "Main_SwitchPlus")]
    [InlineData("guide", "Main_SwitchHome")]
    public void The_small_buttons_use_the_switch_names(string token, string key)
    {
        Assert.Equal(Strings.ResourceManager.GetString(key, Strings.Culture),
            MainWindow.FriendlyToken(token, ControllerPromptStyle.SwitchAdapter));
    }

    // Nobody has checked what an adapter does with Capture, so it is not named
    // as one there. Mode 5 sends it from touch, so there it is.
    [Fact]
    public void Capture_is_named_only_where_the_firmware_says_so()
    {
        Assert.NotEqual(Strings.Main_SwitchCapture, MainWindow.FriendlyToken("touch", ControllerPromptStyle.SwitchAdapter));
        Assert.Equal(Strings.Main_SwitchCapture, MainWindow.FriendlyToken("touch", ControllerPromptStyle.SwitchDirect));
    }

    static ModeSheet Mode(string name, params Binding[] bindings)
    {
        var sheet = new ModeSheet { Type = SheetType.ProfileName, ModeName = name, CsvFileName = "game.csv" };
        sheet.Bindings.AddRange(bindings);
        return sheet;
    }

    static Binding Bind(string output, string function, params string[] inputs) =>
        new(0, output, function, inputs, inputs.Select((_, i) => i + 2).ToArray());

    // Each mode carries its own USB mode, so one printed page can hold both.
    [Fact]
    public void The_reference_sheet_follows_each_modes_usb_mode()
    {
        var doc = new ProfileDocument();
        doc.Sheets.Add(Mode("Adapter", Bind("A", "normal", "lip")));
        doc.Sheets.Add(Mode("Direct", Bind("enable_DS3_emulation", "", "5"), Bind("A", "normal", "lip")));

        var html = ReferenceSheet.Build(doc, new DateTime(2026, 11, 29), ControllerPromptStyle.SwitchAdapter);

        var b = string.Format(Strings.Main_SwitchFaceButton, "B");
        var a = string.Format(Strings.Main_SwitchFaceButton, "A");
        Assert.Matches("<th scope=row>Lip</th><td><div>" + b + "</div></td><td><div>" + a + "</div></td>", html);
    }

    const string Csv =
        "Profile Name,,Solo\n" +
        "game.csv\n" +
        "Outputs,Function,usb\n" +
        "right_trigger,normal,lip\n";

    ProfileFile _file = ProfileFile.Load(Csv);

    // Device View, where the app opens and where Drew programs.
    MainWindow Open(string grouping)
    {
        var s = Settings.Load();
        s.Model = "FPS"; // the diagram's zones depend on it, and neighbours change it
        s.TutorialSeen = true;
        s.DeviceCards = false;
        s.RememberWindow = false;
        s.PickerGrouping = grouping;
        Settings.Save(s);
        var w = new MainWindow();
        w.Show();
        w.LoadProfile(_file);
        w.SelectZoneForPreview("lip");
        w.CycleLabelStyleForPreview(); // plain English -> Xbox
        w.CycleLabelStyleForPreview(); // Xbox -> Switch
        Dispatcher.UIThread.RunJobs();
        w.UpdateLayout();
        return w;
    }

    static Control OpenPicker(MainWindow w)
    {
        var press = w.GetVisualDescendants().OfType<Button>()
            .First(b => (AutomationProperties.GetName(b) ?? "").StartsWith("Game button pressed by"));
        press.Flyout!.ShowAt(press);
        Dispatcher.UIThread.RunJobs();
        w.UpdateLayout();
        return (Control)((Flyout)press.Flyout!).Content!;
    }

    static List<Button> Items(Control root) => root.GetVisualDescendants().OfType<Button>().ToList();

    [AvaloniaFact]
    public void The_words_button_says_switch_and_why()
    {
        var w = Open("Flat");
        var words = w.GetVisualDescendants().OfType<Button>().First(b => b.Name == "LabelStyleButton");
        Assert.Equal(Strings.Main_WordsSwitchStyle, words.Content);
        Assert.Equal(Strings.Main_WordsAreShownAsSwitch, AutomationProperties.GetName(words));
        Assert.Equal(Strings.Main_WordsSwitchHelp, AutomationProperties.GetHelpText(words));
        Assert.Equal(Strings.Main_WordsSwitchHelp, ToolTip.GetTip(words));
        w.Close();
    }

    // A Switch player chooses once, not on every launch. Checked through the
    // window's own settings, not the file, which parallel tests repoint.
    [AvaloniaFact]
    public void The_words_choice_is_saved()
    {
        MainWindow.RememberLabelStyle = true;
        try
        {
            var w = Open("Flat");
            Assert.Equal(3, w.SavedLabelStyleForPreview);
            w.Close();
        }
        finally
        {
            MainWindow.RememberLabelStyle = false;
            var s = Settings.Load();
            s.LabelStyle = 1;
            Settings.Save(s);
        }
    }

    [Theory]
    [InlineData(3, 3)]
    [InlineData(0, 0)]
    [InlineData(7, 1)]
    [InlineData(-1, 1)]
    public void A_saved_words_choice_is_read_back(int saved, int shown) =>
        Assert.Equal(shown, MainWindow.LabelStyleFrom(new AppSettings { LabelStyle = saved }));

    // One Switch B in the list, not one per spelling, and it says what the
    // file gets: picking Switch B writes A, the button the adapter turns into B.
    [AvaloniaFact]
    public void Picking_switch_b_writes_xbox_a()
    {
        var w = Open("Flat");
        var b = string.Format(Strings.Main_SwitchFaceButton, "B");
        var hits = Items(OpenPicker(w)).Where(i => AutomationProperties.GetName(i) == b).ToList();

        var only = Assert.Single(hits);
        Assert.Equal(string.Format(Strings.Outputs_WrittenAs, "A"), AutomationProperties.GetHelpText(only));

        only.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        Assert.Equal("A", w.CurrentSheetForPreview!.Bindings.Single().Output);

        _file.Dirty = false;
        w.Close();
    }

    [AvaloniaFact]
    public void The_controller_group_is_headed_as_the_switch()
    {
        var w = Open("Detailed");
        var root = OpenPicker(w);
        var controller = Items(root).First(i => (AutomationProperties.GetName(i) ?? "").StartsWith("Controller"));
        controller.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();

        var names = Items(root).Select(i => AutomationProperties.GetName(i) ?? "").ToList();
        Assert.Contains(names, n => n.StartsWith(Strings.Outputs_SwitchButtons));
        Assert.DoesNotContain(names, n => n.StartsWith(Strings.Outputs_PlayStationButtons));
        Assert.DoesNotContain(names, n => n.StartsWith(Strings.Outputs_XboxButtons));

        var group = Items(root).First(i => (AutomationProperties.GetName(i) ?? "").StartsWith(Strings.Outputs_SwitchButtons));
        group.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        Dispatcher.UIThread.RunJobs();
        // Read the way a Switch is: A, B, X, Y by the Switch's own letters.
        var faces = Items(root).Select(i => AutomationProperties.GetName(i) ?? "")
            .Where(n => n.StartsWith(string.Format(Strings.Main_SwitchFaceButton, ""))).ToList();
        Assert.Equal(new[] { "A", "B", "X", "Y" }.Select(l => string.Format(Strings.Main_SwitchFaceButton, l)), faces);
        w.Close();
    }
}
