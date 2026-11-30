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

    internal Desktop4View(LocalAccount account)
    {
        _account = account;
        InitializeComponent();
        ShowMode(!account.Exists);
    }

    internal bool TrySubmit()
    {
        string username = Username.Text.Trim();
        string password = Password.Password;
        if (username.Length == 0) return Missing(Username, "Enter your username.");
        if (password.Length == 0) return Missing(Password, "Enter your password.");

        bool clearPasswords = true;
        try
        {
            if (_setup && _account.Exists) ShowMode(setup: false);
            if (_setup)
            {
                if (password.Length < 10 || password != Confirmation.Password)
                {
                    clearPasswords = false;
                    return password.Length < 10
                        ? Missing(Password, "Use at least 10 characters for the password.")
                        : Missing(Confirmation, "Enter the same password again.");
                }
                try
                {
                    _account.Create(username, password);
                    ShowMode(setup: false);
                }
                catch (SqliteException error) when (error.SqliteExtendedErrorCode == 1555)
                {
                    ShowMode(setup: false);
                    return Missing(Password, "An account has already been created. Enter its credentials to sign in.");
                }
            }
            else if (!_account.Verify(username, password))
            {
                return Missing(Password, "The username or password is incorrect.");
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
            if (clearPasswords)
            {
                Password.Clear();
                Confirmation.Clear();
            }
        }
    }

    private void ShowMode(bool setup)
    {
        _setup = setup;
        LoginHeading.Text = setup ? "Set up TrackDeck" : "Welcome Back!";
        LoginHint.Text = setup
            ? "Create a local account for this Windows profile. Use at least 10 characters for the password."
            : "Sign in to manage equipment and assets";
        ConfirmPanel.Visibility = setup ? Visibility.Visible : Visibility.Collapsed;
        SubmitCaption.Text = setup ? "CREATE ACCOUNT" : "LOGIN";
        AutomationProperties.SetName(PrototypeLink1, setup ? "Create account" : "Login");
    }

    private bool Missing(Control control, string message)
    {
        LoginFeedback.Text = message;
        control.Focus();
        return false;
    }
}
