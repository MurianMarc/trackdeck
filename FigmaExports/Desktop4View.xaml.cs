using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using TrackDeck;
using Microsoft.Data.Sqlite;

namespace FigmaExports;

public partial class Desktop4View : UserControl
{
    private readonly LocalAccount _account;
    private bool _setup;
    private readonly bool _demo;

    internal Desktop4View(LocalAccount account, bool demo = false)
    {
        _account = account;
        _demo = demo;
        InitializeComponent();
        DemoHint.Visibility = demo ? Visibility.Visible : Visibility.Collapsed;
        DemoButton.Visibility = demo ? Visibility.Collapsed : Visibility.Visible;
        ShowMode(!account.Exists);
    }

    internal bool TrySubmit()
    {
        string username = Username.Text.Trim();
        string password = ReadPassword(Password, PasswordVisible);
        Control passwordEditor = PasswordVisible.Visibility == Visibility.Visible ? PasswordVisible : Password;
        Control confirmationEditor = ConfirmationVisible.Visibility == Visibility.Visible ? ConfirmationVisible : Confirmation;
        LoginFeedback.Text = "";
        if (username.Length == 0) return Missing(Username, "Enter your username.");
        if (password.Length == 0) return Missing(passwordEditor, "Enter your password.");

        bool clearPasswords = true;
        try
        {
            if (_setup && _account.Exists) ShowMode(setup: false);
            if (_setup)
            {
                if (password.Length < 10 || password != ReadPassword(Confirmation, ConfirmationVisible))
                {
                    clearPasswords = false;
                    return password.Length < 10
                        ? Missing(passwordEditor, "Use at least 10 characters for the password.")
                        : Missing(confirmationEditor, "Enter the same password again.");
                }
                try
                {
                    _account.Create(username, password);
                    ShowMode(setup: false);
                }
                catch (SqliteException error) when (error.SqliteExtendedErrorCode == 1555)
                {
                    ShowMode(setup: false);
                    return Missing(passwordEditor, "An account has already been created. Enter its credentials to sign in.");
                }
            }
            else if (!_account.Verify(username, password))
            {
                return Missing(passwordEditor, "The username or password is incorrect.");
            }
            return true;
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or SqliteException)
        {
            LoginFeedback.Text = "TrackDeck could not access the local account. Try again.";
            return false;
        }
        finally
        {
            if (clearPasswords) ResetPasswords();
        }
    }

    private void ShowMode(bool setup)
    {
        _setup = setup;
        LoginHeading.Text = setup ? "Set up TrackDeck" : "Sign in";
        LoginHint.Text = setup
            ? "Create a local account for this Windows profile. Use at least 10 characters for the password."
            : _demo ? "Sign in to the demo workspace" : "Sign in to TrackDeck";
        ConfirmPanel.Visibility = setup ? Visibility.Visible : Visibility.Collapsed;
        SubmitCaption.Text = setup ? "Create account" : "Log in";
        AutomationProperties.SetName(PrototypeLink1, setup ? "Create account" : "Login");
    }

    private static string ReadPassword(PasswordBox masked, TextBox revealed) =>
        revealed.Visibility == Visibility.Visible ? revealed.Text : masked.Password;

    private void RevealPassword(object sender, RoutedEventArgs e) =>
        TogglePassword(Password, PasswordVisible, PasswordToggle, "password");

    private void RevealConfirmation(object sender, RoutedEventArgs e) =>
        TogglePassword(Confirmation, ConfirmationVisible, ConfirmationToggle, "password confirmation");

    private static void TogglePassword(PasswordBox masked, TextBox revealed, Button toggle, string label)
    {
        bool show = revealed.Visibility != Visibility.Visible;
        if (show)
        {
            revealed.Text = masked.Password;
            masked.Clear();
        }
        else
        {
            masked.Password = revealed.Text;
            revealed.Clear();
        }
        SetVisibility(masked, revealed, toggle, label, show);
        // Keep focus on the toggle so keyboard users can reverse the action immediately.
    }

    private static void SetVisibility(PasswordBox masked, TextBox revealed, Button toggle, string label, bool show)
    {
        masked.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        revealed.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        toggle.Content = show ? "Hide" : "Show";
        string action = $"{toggle.Content} {label}";
        toggle.ToolTip = action;
        AutomationProperties.SetName(toggle, action);
    }

    internal void ResetPasswords()
    {
        Password.Clear();
        PasswordVisible.Clear();
        Confirmation.Clear();
        ConfirmationVisible.Clear();
        SetVisibility(Password, PasswordVisible, PasswordToggle, "password", false);
        SetVisibility(Confirmation, ConfirmationVisible, ConfirmationToggle, "password confirmation", false);
    }

    private bool Missing(Control control, string message)
    {
        LoginFeedback.Text = message;
        control.Focus();
        return false;
    }
}
