using TokenHound.App.Presentation;
using TokenHound.App.ViewModels;
using TokenHound.Infrastructure.Configuration;

namespace TokenHound.App.Linux.UI;

internal static class HudAppearanceCards
{
    internal static Gtk.Box Size(HudSizeSettingsViewModel model)
    {

        var card = Card("HUD Size");
        var slider = Slider(model.Minimum, model.Maximum, model.Step);
        var value = Gtk.Label.New(model.Label);
        var status = Gtk.Label.New("");
        var apply = Button("Apply", model.Apply);
        card.Append(slider);
        card.Append(value);
        card.Append(Presets(model, apply));
        card.Append(status);

        void Refresh()
        {

            slider.SetValue(model.Percent);
            value.SetText(model.Label);
            apply.SetSensitive(model.CanApply);
            status.SetText(model.ApplyError ?? (model.IsApplied ? "Settings applied" : ""));
        }

        Refresh();
        slider.OnValueChanged += (_, _) =>
        {

            model.Percent = (int)Math.Round(slider.GetValue());
            slider.SetValue(model.Percent);
        };
        model.PropertyChanged += (_, _) => Refresh();

        return card;
    }

    private static Gtk.Box Presets(HudSizeSettingsViewModel model, Gtk.Button apply)
    {

        var row = Gtk.Box.New(Gtk.Orientation.Horizontal, 6);
        row.Append(Button("Small", () => model.SetPreset(HudSizeSettingsViewModel.SMALL_PERCENT)));
        row.Append(Button("Default", () => model.SetPreset(HudSizeSettings.DEFAULT_PERCENT)));
        row.Append(Button("Large", () => model.SetPreset(HudSizeSettingsViewModel.LARGE_PERCENT)));
        row.Append(apply);

        return row;
    }

    internal static Gtk.Box Backdrop()
    {

        var model = HudBackdropSettingsViewModel.Create(new HudBackdropStore(), HudBackdropPreference.Current);
        var card = Card("HUD Background");
        var check = Gtk.CheckButton.NewWithLabel("Translucent background");
        var slider = Slider(model.Minimum, model.Maximum, 1);
        var value = Gtk.Label.New("");
        card.Append(check);
        card.Append(slider);
        card.Append(value);

        void Refresh()
        {

            check.SetActive(model.IsEnabled);
            slider.SetSensitive(model.IsEnabled);
            slider.SetValue(model.Transparency);
            value.SetText(model.ApplyError ?? $"Transparency: {model.Transparency}%");
        }

        Refresh();
        check.OnToggled += (_, _) => model.IsEnabled = check.GetActive();
        slider.OnValueChanged += (_, _) => model.Transparency = (int)Math.Round(slider.GetValue());
        model.PropertyChanged += (_, _) => Refresh();

        return card;
    }

    private static Gtk.Scale Slider(int minimum, int maximum, int step)
    {

        var slider = Gtk.Scale.NewWithRange(
            Gtk.Orientation.Horizontal,
            minimum,
            maximum,
            step
        );
        slider.SetDrawValue(false);

        return slider;
    }

    private static Gtk.Button Button(string label, Action action)
    {

        var button = Gtk.Button.NewWithLabel(label);
        button.AddCssClass("th-button");
        button.OnClicked += (_, _) => action();

        return button;
    }

    private static Gtk.Box Card(string heading)
    {

        var card = Gtk.Box.New(Gtk.Orientation.Vertical, 8);
        card.AddCssClass("th-card");
        var title = Gtk.Label.New(heading);
        title.AddCssClass("th-section-title");
        title.SetXalign(0);
        card.Append(title);

        return card;
    }
}
