// ... existing imports ...
using Microsoft.Toolkit.Uwp.Notifications;
using SubscriptionManager.Models;
using SubscriptionManager.Utilities;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json.Serialization;
using System.Reflection;
using System.Runtime.Versioning;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Resources;
using System.Windows.Threading;
using Vanara.PInvoke;
using Vanara.Windows.Shell;
using Velopack;
using Velopack.Sources;
using Velopack.Windows;
using Application = System.Windows.Application;
using CheckBox = System.Windows.Controls.CheckBox;
using ComboBox = System.Windows.Controls.ComboBox;
using Control = System.Windows.Controls.Control;
using Cursors = System.Windows.Input.Cursors;
using DataFormats = System.Windows.DataFormats;
using DragDropEffects = System.Windows.DragDropEffects;
using FontFamily = System.Windows.Media.FontFamily;
using ListBox = System.Windows.Controls.ListBox;
using MessageBox = System.Windows.MessageBox;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;
using NotifyIcon = System.Windows.Forms.NotifyIcon;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using Panel = System.Windows.Controls.Panel;
using Path = System.IO.Path;
using RadioButton = System.Windows.Controls.RadioButton;
using SaveFileDialog = Microsoft.Win32.SaveFileDialog;
using TextBox = System.Windows.Controls.TextBox;
using ToolTip = System.Windows.Controls.ToolTip;
using Window = System.Windows.Window;

[assembly: SupportedOSPlatform("windows")]

namespace SubscriptionManager
{
    public class TeamMemberViewModel : INotifyPropertyChanged
    {
        [JsonPropertyName("userId")]
        public string UserId { get; set; } = string.Empty;

        private string _displayName = string.Empty;

        [JsonPropertyName("displayName")]
        public string DisplayName
        {
            get => _displayName;
            set { _displayName = value; OnPropertyChanged(nameof(DisplayName)); OnPropertyChanged(nameof(DisplayNameWithYou)); }
        }

        [JsonPropertyName("email")]
        public string Email { get; set; } = string.Empty;

        private bool _isAdmin;

        [JsonPropertyName("isAdmin")]
        public bool IsAdmin
        {
            get => _isAdmin;
            set { _isAdmin = value; OnPropertyChanged(nameof(IsAdmin)); }
        }

        private bool _isCurrentUser;

        [JsonPropertyName("isCurrentUser")]
        public bool IsCurrentUser
        {
            get => _isCurrentUser;
            set { _isCurrentUser = value; OnPropertyChanged(nameof(IsCurrentUser)); OnPropertyChanged(nameof(DisplayNameWithYou)); }
        }

        public string DisplayNameWithYou => IsCurrentUser ? $"{DisplayName} (You)" : DisplayName;

        [JsonPropertyName("canBeMadeAdmin")]
        public bool CanBeMadeAdmin { get; set; }

        [JsonPropertyName("canBeDemoted")]
        public bool CanBeDemoted { get; set; }

        [JsonPropertyName("canBeRemoved")]
        public bool CanBeRemoved { get; set; }

        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string propertyName) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    public partial class MainWindow : Window, INotifyPropertyChanged
    {
        // ... (Existing Event Handlers) ...
        private void NameTextBox_TextChanged(object sender, TextChangedEventArgs e)
        {
            _categoryDebounceTimer.Stop();

            if (string.IsNullOrWhiteSpace(NameTextBox.Text) || NameTextBox.Text.Length < 3)
            {
                CategoryTextBox.Text = "";
                return;
            }

            CategoryTextBox.Text = "Detecting...";
            _categoryDebounceTimer.Start();
        }

        private async void CategoryDebounceTimer_Tick(object? sender, EventArgs e)
        {
            _categoryDebounceTimer.Stop();
            if (CategoryTextBox.Text != "Detecting...") return;

            try
            {
                var category = await _firebaseAuthRestClient.GetCategorySuggestion(NameTextBox.Text.Trim());
                CategoryTextBox.Text = string.IsNullOrWhiteSpace(category) ? "Other" : category;
            }
            catch { CategoryTextBox.Text = "Other"; }
        }

        private CollectionViewSource? _subscriptionsViewSource;
        private ObservableCollection<Subscription> _subscriptionsCollection = new ObservableCollection<Subscription>();
        public enum ToastType { Success, Warning, Error }
        private bool isSignInVisible = true;
        private readonly FirebaseAuthRestClient _firebaseAuthRestClient = null!;
        private UserProfile _userProfile = new UserProfile();
        private readonly ObservableCollection<Team> _userTeams = new ObservableCollection<Team>();
        private Team? _currentTeam;
        private bool _isAdminUnlocked = false;
        private string? _editingSubscriptionId;
        private Subscription? _subscriptionToDelete;
        private readonly DispatcherTimer _notificationTimer = null!;
        private readonly DispatcherTimer _autoCloseTimer = null!;
        private readonly DispatcherTimer _snoozeTimer = null!;
        private bool _isSnoozed;
        private static readonly HttpClient _httpClient = new();
        private NotifyIcon? _notifyIcon;
        private readonly string _appVersion = null!;
        private readonly string _settingsFilePath = null!;
        private NotificationSettings _notificationSettings = new();
        private readonly DispatcherTimer _copiedConfirmationTimer = null!;
        private readonly DispatcherTimer _toastTimer = null!;
        private readonly BlurEffect _blurEffect = new() { Radius = 15, KernelType = KernelType.Gaussian };
        private readonly DispatcherTimer _categoryDebounceTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
        private readonly ObservableCollection<TeamMemberViewModel> _teamMembers = new ObservableCollection<TeamMemberViewModel>();
        private readonly ObservableCollection<ActivityLogEntry> _activityLog = new ObservableCollection<ActivityLogEntry>();
        private TeamMemberViewModel? _memberToAction;
        private bool _isDeletingAll = false;
        private string _currentStatusFilter = "All";
        private ListSortDirection _currentSortDirection = ListSortDirection.Ascending;
        private string _currentSortProperty = "Name";
        private string _searchText = string.Empty;
        private readonly string _userSettingsFilePath = null!;
        private string _copyrightText = string.Empty;
        public string CopyrightText { get => _copyrightText; set { _copyrightText = value; OnPropertyChanged(nameof(CopyrightText)); } }
        private string _totalMonthlyCost = "₹0.00";
        public string TotalMonthlyCost { get => _totalMonthlyCost; set { _totalMonthlyCost = value; OnPropertyChanged(nameof(TotalMonthlyCost)); } }
        private string _totalYearlyCost = "₹0.00";
        public string TotalYearlyCost { get => _totalYearlyCost; set { _totalYearlyCost = value; OnPropertyChanged(nameof(TotalYearlyCost)); } }
        public event PropertyChangedEventHandler? PropertyChanged;
        protected void OnPropertyChanged(string propertyName) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        public record NotificationItem(string Name, int Days, string Status);

        public MainWindow()
        {
            InitializeComponent();
            _subscriptionsViewSource = new CollectionViewSource();
            _subscriptionsViewSource.Source = _subscriptionsCollection;

            try { AppSettingsManager.LoadSettings(); }
            catch (Exception ex) { MessageBox.Show($"Configuration Error: {ex.Message}"); Application.Current.Shutdown(); return; }

            this.DataContext = this;
            _firebaseAuthRestClient = new FirebaseAuthRestClient(AppSettingsManager.Config!.Firebase.ApiKey);

            string appDataPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string appFolderPath = Path.Combine(appDataPath, "TrackarooApp");
            Directory.CreateDirectory(appFolderPath);

            _settingsFilePath = Path.Combine(appFolderPath, "notification_settings.json");
            _userSettingsFilePath = Path.Combine(appFolderPath, "user_settings.json");

            LoadNotificationSettings();

            _notificationTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(_notificationSettings.NotificationIntervalMinutes) };
            _notificationTimer.Tick += NotificationTimer_Tick;
            _autoCloseTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(_notificationSettings.NotificationVisibilitySeconds) };
            _autoCloseTimer.Tick += AutoCloseTimer_Tick;
            _snoozeTimer = new DispatcherTimer();
            _snoozeTimer.Tick += SnoozeTimer_Tick;
            _copiedConfirmationTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
            _copiedConfirmationTimer.Tick += CopiedConfirmationTimer_Tick;
            _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(4) };
            _toastTimer.Tick += ToastTimer_Tick;
            _categoryDebounceTimer.Tick += CategoryDebounceTimer_Tick;

            _appVersion = Assembly.GetExecutingAssembly().GetName().Version?.ToString() ?? "5.8.0";
            VersionText.Text = $"Version {_appVersion}";
            CopyrightText = $"Copyright © {DateTime.Now.Year} Trackaroo | All Rights Reserved";

            SyncStartupCheckbox();
            InitializeNotifyIcon();
            LoadUserSettings();

            TeamMembersListView.ItemsSource = _teamMembers;
            ActivityLogListView.ItemsSource = _activityLog;

            SortComboBox.Items.Add(new ComboBoxItem { Content = "Name" });
            SortComboBox.Items.Add(new ComboBoxItem { Content = "Cost" });
            SortComboBox.Items.Add(new ComboBoxItem { Content = "Expiry Date" });
            SortComboBox.SelectedIndex = 0;

            ToggleFormButton_Click(this, new RoutedEventArgs());
        }

        #region Authentication and Team Loading
        private async void LoginButton_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                LoginButton.IsEnabled = false;
                string loginEmail = EmailTextBoxLogin.Text;
                string password = ShowPasswordCheckBox.IsChecked == true ? PasswordTextBoxLogin.Text : PasswordBoxLogin.Password;
                bool success = await _firebaseAuthRestClient.SignInWithEmailPassword(loginEmail, password);
                if (success)
                {
                    if (RememberMeCheckBox.IsChecked == true) { SaveUserSettings(new UserSettings(loginEmail)); } else { SaveUserSettings(new UserSettings(null)); }
                    await PostAuthenticationFlow();
                }
                else
                {
                    ShowInfoAlert("Login Failed", "Invalid credentials. Please check your details and try again.");
                }
            }
            catch (Exception ex)
            {
                // ✅ FIX: Directly show the message without "An unexpected error occurred" prefix, 
                // because the rest client now produces friendly messages.
                ShowInfoAlert("Login Failed", ex.Message);
            }
            finally
            {
                Dispatcher.Invoke(() => LoginButton.IsEnabled = true);
            }
        }

        private async void SignUpButton_Click(object sender, RoutedEventArgs e)
        {
            string signUpPassword = ShowSignUpPasswordCheckBox.IsChecked == true ? PasswordTextBoxSignUp.Text : PasswordBoxSignUp.Password;
            string confirmPassword = ShowConfirmPasswordCheckBox.IsChecked == true ? PasswordTextBoxConfirmSignUp.Text : PasswordBoxConfirmSignUp.Password;
            if (string.IsNullOrWhiteSpace(DisplayNameTextBoxSignUp.Text) || string.IsNullOrWhiteSpace(EmailTextBoxSignUp.Text) || string.IsNullOrWhiteSpace(signUpPassword))
            { ShowInfoAlert("Sign Up Failed", "Display Name, Email, and Password cannot be empty."); return; }
            if (signUpPassword != confirmPassword) { ShowInfoAlert("Sign Up Failed", "Passwords do not match."); return; }
            try
            {
                SignUpButton.IsEnabled = false;
                await _firebaseAuthRestClient.SignUpAndCreateProfile(EmailTextBoxSignUp.Text, signUpPassword, DisplayNameTextBoxSignUp.Text.Trim(), PhoneNumberTextBoxSignUp.Text.Trim());
                await PostAuthenticationFlow();
            }
            catch (Exception ex) { Debug.WriteLine($"--- SIGN UP FAILED --- \n{ex}"); ShowInfoAlert("Sign Up Failed", ex.Message); }
            finally { Dispatcher.Invoke(() => SignUpButton.IsEnabled = true); }
        }

        private async Task PostAuthenticationFlow()
        {
            LoginScreenGrid.Visibility = Visibility.Collapsed;
            if (string.IsNullOrEmpty(_firebaseAuthRestClient.LocalId))
            { ShowInfoAlert("Authentication Error", "User ID not obtained. Please try again."); LoginScreenGrid.Visibility = Visibility.Visible; return; }
            var userData = await _firebaseAuthRestClient.GetUserData();
            if (userData != null)
            {
                _userProfile = userData.UserProfile;
                _userTeams.Clear();
                foreach (var team in userData.Teams) { _userTeams.Add(team); }
            }

            if (_userTeams.Any())
            {
                if (_userTeams.Count == 1)
                {
                    _currentTeam = _userTeams.First();
                    await LoadDashboardForTeam(_currentTeam);
                    ShowToast("Workspace Opened", "You have only one workspace, so we opened it automatically.");
                }
                else
                {
                    TeamListBox.ItemsSource = _userTeams;
                    SelectTeamView.Visibility = Visibility.Visible;
                    CreateTeamView.Visibility = Visibility.Collapsed;
                    JoinTeamView.Visibility = Visibility.Collapsed;
                    ShowModal(WorkspaceModal);
                }
            }
            else
            {
                SelectTeamView.Visibility = Visibility.Collapsed;
                CreateTeamView.Visibility = Visibility.Visible;
                JoinTeamView.Visibility = Visibility.Collapsed;
                ShowModal(WorkspaceModal);
            }
        }

        private void SwitchTeamButton_Click(object sender, RoutedEventArgs e)
        {
            // ✅ FIX: Allow switching/creating teams even if the user only has 1 team.
            // Previously: if (_userTeams.Count > 1) check prevented opening this menu.

            TeamListBox.ItemsSource = _userTeams;
            SelectTeamView.Visibility = Visibility.Visible;
            CreateTeamView.Visibility = Visibility.Collapsed;
            JoinTeamView.Visibility = Visibility.Collapsed;
            ShowModal(WorkspaceModal);
        }

        private async void SelectTeamButton_Click(object sender, RoutedEventArgs e)
        {
            if (TeamListBox.SelectedItem is Team selectedTeam)
            {
                _currentTeam = selectedTeam;
                await LoadDashboardForTeam(_currentTeam);
            }
            else
            {
                ShowInfoAlert("No Selection", "Please select a workspace to continue.");
            }
        }

        private async void CreateTeamButton_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_firebaseAuthRestClient.LocalId) || string.IsNullOrWhiteSpace(NewTeamNameTextBox.Text))
            { ShowInfoAlert("Input Error", "Team name cannot be empty and user must be authenticated."); return; }
            CreateTeamButton.IsEnabled = false;
            try
            {
                var newTeam = await _firebaseAuthRestClient.CreateTeam(NewTeamNameTextBox.Text.Trim());
                if (newTeam != null)
                {
                    _userTeams.Add(newTeam);
                    _currentTeam = newTeam;
                    await LoadDashboardForTeam(_currentTeam);
                }
            }
            catch (Exception ex) { ShowInfoAlert("Error", $"Could not create team: {ex.Message}"); }
            finally { Dispatcher.Invoke(() => CreateTeamButton.IsEnabled = true); }
        }

        private async void JoinTeamButton_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_firebaseAuthRestClient.LocalId) || string.IsNullOrWhiteSpace(InviteCodeTextBox.Text))
            { ShowInfoAlert("Input Error", "Invite code cannot be empty and user must be authenticated."); return; }
            JoinTeamButton.IsEnabled = false;
            string inviteCode = InviteCodeTextBox.Text.Trim();
            try
            {
                var teamToJoin = await _firebaseAuthRestClient.JoinTeam(inviteCode);
                if (teamToJoin != null)
                {
                    _userTeams.Add(teamToJoin);
                    _currentTeam = teamToJoin;
                    ShowInfoAlert("Success", $"Successfully joined team '{teamToJoin.Name}'!");
                    await LoadDashboardForTeam(_currentTeam);
                }
            }
            catch (Exception ex) { ShowInfoAlert("Join Team Failed", ex.Message); }
            finally { Dispatcher.Invoke(() => JoinTeamButton.IsEnabled = true); }
        }
        #endregion

        #region Data Management
        private async Task LoadDashboardForTeam(Team team)
        {
            HideModal(WorkspaceModal);
            MainDashboardGrid.Visibility = Visibility.Visible;
            if (_userProfile != null && !string.IsNullOrEmpty(_userProfile.DisplayName)) { CurrentUserTextBlock.Text = _userProfile.DisplayName; }
            CurrentTeamNameTextBlock.Text = team.Name;
            InitializeNotifyIcon();
            SyncStartupCheckbox();

            _currentTeam = team;
            _isAdminUnlocked = false;

            Application.Current.Dispatcher.Invoke(() =>
            {
                UpdateAdminControlsState();
            }, DispatcherPriority.ContextIdle);

            var t1 = LoadSubscriptionsAsync(team.Id); var t2 = LoadEmailRecipientsAsync();
            await Task.WhenAll(t1, t2);
            _notificationTimer.Start();
        }

        private async Task LoadSubscriptionsAsync(string teamId)
        {
            if (string.IsNullOrEmpty(teamId)) return;

            try
            {
                var subscriptions = await _firebaseAuthRestClient.GetSubscriptions(teamId);

                _subscriptionsCollection.Clear();
                if (subscriptions != null)
                {
                    foreach (var sub in subscriptions)
                    {
                        _subscriptionsCollection.Add(sub);
                    }
                }

                if (subscriptions != null && subscriptions.Any())
                {
                    _subscriptionsViewSource.GroupDescriptions.Clear();
                    _subscriptionsViewSource.GroupDescriptions.Add(new PropertyGroupDescription("Category"));
                    _subscriptionsViewSource.View.Filter = FilterSubscriptions;
                }

                SubscriptionsListView.ItemsSource = _subscriptionsViewSource.View;

                ApplySort();
                UpdateDashboardStats(_subscriptionsCollection.ToList());
                UpdateAnalytics(_subscriptionsCollection.ToList());
            }
            catch (Exception ex)
            {
                ShowInfoAlert("Database Error", $"Error loading subscriptions: {ex.Message}");
            }
        }

        private void ApplySort()
        {
            if (_subscriptionsViewSource?.View is CollectionView view)
            {
                view.SortDescriptions.Clear();
                view.SortDescriptions.Add(new SortDescription(_currentSortProperty, _currentSortDirection));
            }
        }
        private bool FilterSubscriptions(object obj)
        {
            if (obj is Subscription sub)
            {
                bool statusPass = _currentStatusFilter switch
                {
                    "Active" => sub.ExpiryDateTime.Date > DateTime.Today,
                    "Expiring Soon" => (sub.ExpiryDateTime.Date - DateTime.Today).TotalDays is var days && days >= 0 && days <= 30,
                    "Expired" => sub.ExpiryDateTime.Date < DateTime.Today,
                    _ => true,
                };
                if (!statusPass) return false;

                if (string.IsNullOrWhiteSpace(_searchText)) return true;

                string lowerSearch = _searchText.ToLowerInvariant();
                return (sub.Name?.ToLowerInvariant().Contains(lowerSearch) ?? false)
                    || (sub.Category?.ToLowerInvariant().Contains(lowerSearch) ?? false)
                    || (sub.Notes?.ToLowerInvariant().Contains(lowerSearch) ?? false);
            }
            return false;
        }

        private async void SaveButton_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTeam == null) { ShowInfoAlert("Error", "No active team selected."); return; }
            if (string.IsNullOrWhiteSpace(NameTextBox.Text) || !ExpiryDatePicker.SelectedDate.HasValue) { ShowInfoAlert("Invalid Input", "Subscription Name and Expiry Date are required."); return; }
            if (!double.TryParse(CostTextBox.Text, NumberStyles.Any, CultureInfo.InvariantCulture, out double cost) || cost < 0) { ShowInfoAlert("Invalid Input", "Please enter a valid, non-negative number for the cost."); return; }

            var subscriptionDto = new SubscriptionDto
            {
                Id = _editingSubscriptionId ?? string.Empty,
                Name = NameTextBox.Text?.Trim() ?? string.Empty,
                Category = string.IsNullOrWhiteSpace(CategoryTextBox.Text) ? "Other" : CategoryTextBox.Text.Trim(),
                ExpiryDate = ExpiryDatePicker.SelectedDate.Value.ToUniversalTime().ToString("o"),
                Cost = cost,
                BillingCycle = (BillingCycleComboBox.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? "Monthly",
                Currency = "INR",
                Notes = NotesTextBox.Text?.Trim() ?? string.Empty
            };

            try
            {
                SaveButton.IsEnabled = false;
                var savedSubscription = await _firebaseAuthRestClient.SaveSubscription(_currentTeam.Id, subscriptionDto);
                HideModal(AddEditModal);

                if (!string.IsNullOrEmpty(_editingSubscriptionId))
                {
                    var existing = _subscriptionsCollection.FirstOrDefault(s => s.Id == savedSubscription.Id);
                    if (existing != null)
                    {
                        int index = _subscriptionsCollection.IndexOf(existing);
                        _subscriptionsCollection[index] = savedSubscription;
                    }
                }
                else
                {
                    _subscriptionsCollection.Add(savedSubscription);
                }

                UpdateDashboardStats(_subscriptionsCollection.ToList());
                UpdateAnalytics(_subscriptionsCollection.ToList());
                ShowToast("Success", $"Subscription '{savedSubscription.Name}' saved.");

                if (_notificationSettings.EmailOnUpdate)
                {
                    string action = string.IsNullOrEmpty(_editingSubscriptionId) ? "added" : "updated";
                    string subject = $"Subscription {action}: {savedSubscription.Name}";
                    string body = $"A subscription has been {action} in the '{_currentTeam.Name}' workspace by {_userProfile.DisplayName}.";
                    _ = SendNotificationEmailAsync(subject, body);
                }
            }
            catch (Exception ex)
            {
                ShowInfoAlert("Database Error", $"Could not save: {ex.Message}");
            }
            finally
            {
                SaveButton.IsEnabled = true;
            }
        }

        private void DeleteTeamButton_Click(object sender, RoutedEventArgs e)
        {
            AdminPasswordBox.Password = "";
            PasswordPromptMessage.Text = "SECURITY CHECK: To permanently delete this team, re-enter your password.";
            PasswordOkButton.Tag = "DeleteTeam";
            ShowModal(PasswordPromptModal);
            AdminPasswordBox.Focus();
        }

        private async void ActionConfirmYesButton_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTeam == null) return;
            string teamId = _currentTeam.Id;

            if (_subscriptionToDelete != null && !string.IsNullOrWhiteSpace(_subscriptionToDelete.Id))
            {
                var subToDelete = _subscriptionToDelete;
                try
                {
                    _subscriptionsCollection.Remove(subToDelete);
                    UpdateDashboardStats(_subscriptionsCollection.ToList());
                    UpdateAnalytics(_subscriptionsCollection.ToList());
                    HideModal(ActionConfirmModal);

                    await _firebaseAuthRestClient.DeleteSubscription(teamId, subToDelete.Id);

                    ShowToast("Deleted", $"Subscription '{subToDelete.Name}' was deleted.");
                    if (_notificationSettings.EmailOnDelete)
                    {
                        string subject = $"Subscription Deleted: {subToDelete.Name}";
                        string body = $"The subscription '{subToDelete.Name}' has been deleted.";
                        _ = SendNotificationEmailAsync(subject, body);
                    }
                }
                catch (Exception ex)
                {
                    _subscriptionsCollection.Add(subToDelete);
                    ShowInfoAlert("Database Error", $"Error deleting subscription: {ex.Message}");
                }
            }
            else if (_memberToAction != null)
            {
                await RemoveUserFromTeamAsync(_memberToAction);
                HideModal(ActionConfirmModal);
            }
            else if (_isDeletingAll)
            {
                try
                {
                    var backupList = _subscriptionsCollection.ToList();
                    _subscriptionsCollection.Clear();
                    UpdateDashboardStats(new List<Subscription>());
                    HideModal(ActionConfirmModal);

                    foreach (var sub in backupList)
                    {
                        await _firebaseAuthRestClient.DeleteSubscription(teamId, sub.Id);
                    }
                    ShowToast("Deleted", "All subscriptions have been deleted.");
                }
                catch (Exception ex)
                {
                    ShowInfoAlert("Error", $"Failed to delete all subscriptions: {ex.Message}");
                    await LoadSubscriptionsAsync(teamId);
                }
            }

            _subscriptionToDelete = null;
            _memberToAction = null;
            _isDeletingAll = false;
        }

        private void ActionConfirmNoButton_Click(object sender, RoutedEventArgs e)
        {
            _subscriptionToDelete = null;
            _memberToAction = null;
            _isDeletingAll = false;
            HideModal(ActionConfirmModal);
        }

        private void DeleteAllButton_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTeam == null) return;
            if (_subscriptionsCollection.Any())
            {
                _isDeletingAll = true;
                ActionConfirmTitle.Text = "Delete All Subscriptions";
                ActionConfirmMessage.Text = "Are you sure you want to permanently delete ALL subscriptions? This action cannot be undone.";
                ShowModal(ActionConfirmModal);
            }
            else
            {
                ShowInfoAlert("No Data", "There are no subscriptions to delete.");
            }
        }

        private async Task RemoveUserFromTeamAsync(TeamMemberViewModel member)
        {
            if (_currentTeam == null) return;
            try
            {
                await _firebaseAuthRestClient.RemoveUser(_currentTeam.Id, member.UserId);
                await LoadTeamMembersAsync();
            }
            catch (Exception ex)
            {
                ShowInfoAlert("Error", $"Failed to remove user: {ex.Message}");
            }
        }

        private void ToggleFormButton_Click(object sender, RoutedEventArgs e)
        {
            isSignInVisible = !isSignInVisible;
            Storyboard sb = isSignInVisible ? (Storyboard)this.FindResource("SlideToRight") : (Storyboard)this.FindResource("SlideToLeft");
            sb.Begin();
        }

        private void ThemeToggleButton_Click(object sender, RoutedEventArgs e)
        {
            var app = (App)Application.Current;
            app.Resources.MergedDictionaries.Clear();
            ResourceDictionary theme = new ResourceDictionary();
            if (ThemeToggleButton.IsChecked == true)
                theme.Source = new Uri("Themes/DarkTheme.xaml", UriKind.Relative);
            else
                theme.Source = new Uri("Themes/LightTheme.xaml", UriKind.Relative);
            app.Resources.MergedDictionaries.Add(theme);
        }

        private void ShowPasswordCheckBox_Click(object sender, RoutedEventArgs e) => TogglePasswordVisibility(PasswordBoxLogin, PasswordTextBoxLogin, ShowPasswordCheckBox.IsChecked == true);
        private void ShowSignUpPasswordCheckBox_Click(object sender, RoutedEventArgs e) => TogglePasswordVisibility(PasswordBoxSignUp, PasswordTextBoxSignUp, ShowSignUpPasswordCheckBox.IsChecked == true);
        private void ShowConfirmPasswordCheckBox_Click(object sender, RoutedEventArgs e) => TogglePasswordVisibility(PasswordBoxConfirmSignUp, PasswordTextBoxConfirmSignUp, ShowConfirmPasswordCheckBox.IsChecked == true);
        private void ShowProfileNewPasswordCheckBox_Click(object sender, RoutedEventArgs e) => TogglePasswordVisibility(ProfileNewPasswordBox, ProfileNewPasswordTextBox, ShowProfileNewPasswordCheckBox.IsChecked == true);
        private void ShowProfileConfirmPasswordCheckBox_Click(object sender, RoutedEventArgs e) => TogglePasswordVisibility(ProfileConfirmPasswordBox, ProfileConfirmPasswordTextBox, ShowProfileConfirmPasswordCheckBox.IsChecked == true);
        private void ShowSmtpPasswordCheckBox_Click(object sender, RoutedEventArgs e) => TogglePasswordVisibility(SmtpPasswordBox, SmtpPasswordTextBox, ShowSmtpPasswordCheckBox.IsChecked == true);

        private void TogglePasswordVisibility(PasswordBox pBox, TextBox tBox, bool isVisible)
        {
            if (isVisible) { tBox.Text = pBox.Password; tBox.Visibility = Visibility.Visible; pBox.Visibility = Visibility.Collapsed; }
            else { pBox.Password = tBox.Text; pBox.Visibility = Visibility.Visible; tBox.Visibility = Visibility.Collapsed; }
        }

        private void LogoutButton_Click(object sender, RoutedEventArgs e)
        {
            _firebaseAuthRestClient.SignOut();
            SaveUserSettings(new UserSettings(null));
            MainDashboardGrid.Visibility = Visibility.Collapsed;
            LoginScreenGrid.Visibility = Visibility.Visible;
            PasswordBoxLogin.Password = ""; PasswordTextBoxLogin.Text = ""; ShowPasswordCheckBox.IsChecked = false;
            _notificationTimer.Stop(); _notifyIcon?.Dispose(); _notifyIcon = null;
            SubscriptionsListView.ItemsSource = null;
            _userTeams.Clear(); _teamMembers.Clear(); _activityLog.Clear(); _currentTeam = null;
        }

        private void ForgotPasswordTextBlock_MouseDown(object sender, MouseButtonEventArgs e)
        {
            EmailTextBoxForgot.Text = EmailTextBoxLogin.Text;
            ShowModal(ForgotPasswordModal);
        }

        private async void SendResetLinkButton_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(EmailTextBoxForgot.Text) || !EmailTextBoxForgot.Text.Contains("@"))
            { ShowInfoAlert("Invalid Email", "Please enter a valid email address."); return; }
            try { await _firebaseAuthRestClient.SendPasswordResetEmailAsync(EmailTextBoxForgot.Text); HideModal(ForgotPasswordModal); ShowInfoAlert("Check Your Email", $"A password reset link has been sent to {EmailTextBoxForgot.Text}."); }
            catch (Exception ex) { ShowInfoAlert("Error", ex.Message); }
        }

        private void CancelForgotPassword_Click(object sender, RoutedEventArgs e) => HideModal(ForgotPasswordModal);
        private void ShowCreateTeamViewButton_Click(object sender, RoutedEventArgs e) { SelectTeamView.Visibility = Visibility.Collapsed; CreateTeamView.Visibility = Visibility.Visible; }
        private void ShowJoinTeamViewButton_Click(object sender, RoutedEventArgs e) { SelectTeamView.Visibility = Visibility.Collapsed; JoinTeamView.Visibility = Visibility.Visible; }
        private void CancelCreateTeamButton_Click(object sender, RoutedEventArgs e) { CreateTeamView.Visibility = Visibility.Collapsed; SelectTeamView.Visibility = Visibility.Visible; }
        private void CancelJoinTeamButton_Click(object sender, RoutedEventArgs e) { JoinTeamView.Visibility = Visibility.Collapsed; SelectTeamView.Visibility = Visibility.Visible; }

        private void ShowInviteMemberModal_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTeam != null) { InviteTeamNameTextBlock.Text = $"Team: {_currentTeam.Name}"; InviteCodeDisplayTextBox.Text = _currentTeam.Id; ShowModal(InviteMemberModal); }
        }

        private void CopyInviteCodeButton_Click(object sender, RoutedEventArgs e)
        {
            System.Windows.Clipboard.SetText(InviteCodeDisplayTextBox.Text); CopiedConfirmationTextBlock.Visibility = Visibility.Visible; _copiedConfirmationTimer.Start();
        }

        private void CopiedConfirmationTimer_Tick(object? sender, EventArgs e) { CopiedConfirmationTextBlock.Visibility = Visibility.Collapsed; _copiedConfirmationTimer.Stop(); }
        private void CloseInviteMemberModal_Click(object sender, RoutedEventArgs e) => HideModal(InviteMemberModal);

        private void UpdateDashboardStats(List<Subscription> subscriptions)
        {
            if (subscriptions == null) return;
            int expiringSoon = 0, expired = 0;
            double totalMonthly = 0;
            foreach (var sub in subscriptions)
            {
                double days = (sub.ExpiryDateTime.Date - DateTime.Now.Date).TotalDays;
                if (days < 0) expired++; else if (days <= 30) expiringSoon++;
                totalMonthly += sub.MonthlyCost;
            }
            TotalSubsText.Text = subscriptions.Count.ToString();
            ExpiringSoonText.Text = expiringSoon.ToString();
            ExpiredText.Text = expired.ToString();
            TotalMonthlyCost = totalMonthly.ToString("C", CultureInfo.CurrentCulture);
            TotalYearlyCost = (totalMonthly * 12).ToString("C", CultureInfo.CurrentCulture);
        }

        private async void NotificationTimer_Tick(object? sender, EventArgs e)
        {
            if (!string.IsNullOrEmpty(_firebaseAuthRestClient.RefreshToken) && string.IsNullOrEmpty(_firebaseAuthRestClient.IdToken))
            {
                try { await _firebaseAuthRestClient.RefreshAccessToken(); } catch { return; }
            }
            if (_isSnoozed || NotificationPopup.IsOpen || _currentTeam == null) return;
            var notificationItems = new List<NotificationItem>();
            try
            {
                if (_currentTeam == null) return;
                var subscriptions = await _firebaseAuthRestClient.GetSubscriptions(_currentTeam.Id);
                if (subscriptions != null)
                {
                    foreach (var sub in subscriptions)
                    {
                        int days = (int)(sub.ExpiryDateTime.Date - DateTime.Now.Date).TotalDays;
                        if (days <= 30) { notificationItems.Add(new NotificationItem(sub.Name, days, days < 0 ? "Expired" : "Expiring Soon")); }
                    }
                }
            }
            catch { return; }
            if (notificationItems.Any())
            {
                if (!this.IsVisible && _notifyIcon != null) _notifyIcon.ShowBalloonTip(3000, "Subscription Alert", $"{notificationItems.Count} subscription(s) require attention.", System.Windows.Forms.ToolTipIcon.Warning);
                else if (this.IsVisible) { NotificationItemsControl.ItemsSource = notificationItems; NotificationPopup.IsOpen = true; _autoCloseTimer.Start(); }
                if (_notificationSettings.EmailReminderOn)
                {
                    string body = "The following subscriptions require your attention:\n\n";
                    foreach (var item in notificationItems) { body += $"- {item.Name} ({item.Status})\n"; }
                    _ = SendNotificationEmailAsync("Subscription Reminder", body);
                }
            }
        }
        private void AutoCloseTimer_Tick(object? sender, EventArgs e) { NotificationPopup.IsOpen = false; _autoCloseTimer.Stop(); }
        private void SnoozeTimer_Tick(object? sender, EventArgs e) { _isSnoozed = false; _snoozeTimer.Stop(); _notificationTimer.Start(); NotificationTimer_Tick(null, EventArgs.Empty); }

        private void RemindMeLater_Click(object sender, RoutedEventArgs e)
        {
            NotificationPopup.IsOpen = false;
            _autoCloseTimer.Stop();
            _notificationTimer.Stop();
            _isSnoozed = true;
            _snoozeTimer.Interval = TimeSpan.FromMinutes(_notificationSettings?.SnoozeDurationMinutes ?? 5);
            _snoozeTimer.Start();
        }

        private void NotificationPopupClose_Click(object sender, RoutedEventArgs e) { NotificationPopup.IsOpen = false; _autoCloseTimer.Stop(); }
        private void Notification_MouseDown(object sender, MouseButtonEventArgs e) { this.Activate(); this.WindowState = WindowState.Normal; }

        private void ShowAddSubscriptionModal_Click(object sender, RoutedEventArgs e)
        {
            _editingSubscriptionId = null; ModalTitle.Text = "Add New Subscription"; ClearForm(); BillingCycleComboBox.SelectedIndex = 0; ShowModal(AddEditModal);
        }

        private void EditButton_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is Subscription s)
            {
                _editingSubscriptionId = s.Id; ModalTitle.Text = "Edit Subscription"; NameTextBox.Text = s.Name; CategoryTextBox.Text = s.Category;
                ExpiryDatePicker.SelectedDate = s.ExpiryDateUI; CostTextBox.Text = s.Cost.ToString(CultureInfo.InvariantCulture); NotesTextBox.Text = s.Notes;
                BillingCycleComboBox.SelectedIndex = s.BillingCycle == "Yearly" ? 1 : 0; ShowModal(AddEditModal);
            }
        }

        private void CancelButton_Click(object sender, RoutedEventArgs e) => HideModal(AddEditModal);

        private void DeleteButton_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is Subscription sub)
            {
                _subscriptionToDelete = sub; ActionConfirmTitle.Text = "Confirm Deletion"; ActionConfirmMessage.Text = $"Are you sure you want to permanently delete '{sub.Name}'?"; ShowModal(ActionConfirmModal);
            }
        }

        private void ClearForm()
        {
            NameTextBox.Clear(); CategoryTextBox.Clear(); ExpiryDatePicker.SelectedDate = null; CostTextBox.Text = "0"; BillingCycleComboBox.SelectedIndex = -1; NotesTextBox.Clear();
        }

        private void ShowModal(Grid modal) { PageContentGrid.Effect = _blurEffect; modal.Visibility = Visibility.Visible; }
        private void HideModal(Grid modal) { modal.Visibility = Visibility.Collapsed; PageContentGrid.Effect = null; }
        private void HideAllModals_Click(object sender, MouseButtonEventArgs e) => HideAllModals();

        private void HideAllModals()
        {
            WorkspaceModal.Visibility = Visibility.Collapsed; AddEditModal.Visibility = Visibility.Collapsed; SettingsModal.Visibility = Visibility.Collapsed;
            PasswordPromptModal.Visibility = Visibility.Collapsed; ActionConfirmModal.Visibility = Visibility.Collapsed; InfoAlertModal.Visibility = Visibility.Collapsed;
            InviteMemberModal.Visibility = Visibility.Collapsed; ForgotPasswordModal.Visibility = Visibility.Collapsed; AnalyticsModal.Visibility = Visibility.Collapsed;
            DeleteAccountModal.Visibility = Visibility.Collapsed; PageContentGrid.Effect = null;
        }

        private void ModalContent_MouseDown(object sender, MouseButtonEventArgs e) => e.Handled = true;

        private void ShowInfoAlert(string title, string message)
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.Invoke(() => ShowInfoAlert(title, message)); return; }
            InfoAlertTitle.Text = title; InfoAlertMessage.Text = message; ShowModal(InfoAlertModal);
        }

        private void InfoAlertOkButton_Click(object sender, RoutedEventArgs e) { HideModal(InfoAlertModal); }

        private async void SettingsButton_Click(object sender, RoutedEventArgs e)
        {
            ProfileEmailTextBox.Text = _firebaseAuthRestClient.Email ?? "Not available";
            ProfileDisplayNameTextBox.Text = _userProfile.DisplayName;
            ProfilePhoneNumberTextBox.Text = _userProfile.PhoneNumber;

            ProfileNewPasswordBox.Clear(); ProfileConfirmPasswordBox.Clear();
            ProfileNewPasswordTextBox.Clear(); ProfileConfirmPasswordTextBox.Clear();
            ShowProfileNewPasswordCheckBox.IsChecked = false; ShowProfileConfirmPasswordCheckBox.IsChecked = false;
            ProfileNewPasswordBox.Visibility = Visibility.Visible; ProfileNewPasswordTextBox.Visibility = Visibility.Collapsed;
            ProfileConfirmPasswordBox.Visibility = Visibility.Visible; ProfileConfirmPasswordTextBox.Visibility = Visibility.Collapsed;

            ShowSmtpPasswordCheckBox.IsChecked = false;
            SmtpPasswordBox.Visibility = Visibility.Visible;
            SmtpPasswordTextBox.Visibility = Visibility.Collapsed;
            SmtpPasswordTextBox.Clear();

            LoadNotificationSettingsIntoUI();

            _isAdminUnlocked = false;
            UpdateAdminControlsState();

            ShowModal(SettingsModal);

            try
            {
                var tasks = new List<Task>
                {
                    LoadEmailSettingsAsync(),
                    LoadEmailRecipientsAsync(),
                    LoadTeamMembersAsync(),
                    LoadActivityLogAsync()
                };
                await Task.WhenAll(tasks);
            }
            catch (Exception ex)
            {
                // ✅ UPDATED: Show alert instead of silent Debug.WriteLine so you know if backend fails
                ShowInfoAlert("Data Load Error", $"Failed to load settings data: {ex.Message}");
            }
        }

        private async void SaveAllSettingsButton_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTeam == null) return;
            SaveAllSettingsButton.IsEnabled = false;
            try
            {
                await _firebaseAuthRestClient.UpdateUserProfile(ProfileDisplayNameTextBox.Text.Trim(), ProfilePhoneNumberTextBox.Text.Trim());
                _userProfile.DisplayName = ProfileDisplayNameTextBox.Text.Trim();
                _userProfile.PhoneNumber = ProfilePhoneNumberTextBox.Text.Trim();
                CurrentUserTextBlock.Text = _userProfile.DisplayName;

                string newPassword = ShowProfileNewPasswordCheckBox.IsChecked == true ? ProfileNewPasswordTextBox.Text : ProfileNewPasswordBox.Password;
                string confirmNewPassword = ShowProfileConfirmPasswordCheckBox.IsChecked == true ? ProfileConfirmPasswordTextBox.Text : ProfileConfirmPasswordBox.Password;
                if (!string.IsNullOrWhiteSpace(newPassword))
                {
                    if (newPassword.Length < 6) { ShowInfoAlert("Password Error", "New password must be at least 6 characters long."); return; }
                    if (newPassword != confirmNewPassword) { ShowInfoAlert("Password Error", "The new passwords do not match."); return; }
                    await _firebaseAuthRestClient.ChangePasswordAsync(newPassword);
                }

                var appSettings = new NotificationSettings
                {
                    NotificationIntervalMinutes = int.Parse(NotificationIntervalTextBox.Text),
                    NotificationVisibilitySeconds = int.Parse(NotificationVisibilityTextBox.Text),
                    SnoozeDurationMinutes = int.Parse(SnoozeDurationTextBox.Text),
                    EmailReminderDays = int.Parse(EmailReminderDaysTextBox.Text),
                    EmailReminderFrequencyDays = int.Parse(EmailReminderFrequencyTextBox.Text),
                    EnableEmailNotifications = EnableEmailNotificationsCheckBox.IsChecked ?? true,
                    EmailOnUpdate = EmailOnUpdateCheckBox.IsChecked ?? true,
                    EmailOnDelete = EmailOnDeleteCheckBox.IsChecked ?? true,
                    EmailReminderOn = EmailOnReminderCheckBox.IsChecked ?? true
                };
                await File.WriteAllTextAsync(_settingsFilePath, JsonSerializer.Serialize(appSettings));
                _notificationSettings = appSettings;
                _notificationTimer.Interval = TimeSpan.FromMinutes(_notificationSettings.NotificationIntervalMinutes);
                _autoCloseTimer.Interval = TimeSpan.FromSeconds(_notificationSettings.NotificationVisibilitySeconds);

                if (_isAdminUnlocked)
                {
                    string smtpPassword = ShowSmtpPasswordCheckBox.IsChecked == true ? SmtpPasswordTextBox.Text : SmtpPasswordBox.Password;
                    var emailSettings = new EmailSettings { SmtpServer = SmtpServerTextBox.Text, SmtpPort = int.TryParse(SmtpPortTextBox.Text, out int port) ? port : 587, Username = SmtpUsernameTextBox.Text, Password = SecureStorage.EncryptString(smtpPassword), FromAddress = SmtpFromAddressTextBox.Text };
                    await _firebaseAuthRestClient.SaveEmailSettings(_currentTeam.Id, emailSettings);
                }
                ShowInfoAlert("Success", "All settings have been saved successfully.");
                HideModal(SettingsModal);
            }
            catch (FormatException) { ShowInfoAlert("Input Error", "Please ensure all numeric fields in the Application tab contain valid numbers."); }
            catch (Exception ex) { ShowInfoAlert("Error", $"Failed to save settings: {ex.Message}"); }
            finally { SaveAllSettingsButton.IsEnabled = true; }
        }

        private void CloseSettingsButton_Click(object sender, RoutedEventArgs e) => HideModal(SettingsModal);

        // ✅ FIX 3: Updated PasswordOkButton_Click to use the new method
        private async void PasswordOkButton_Click(object sender, RoutedEventArgs e)
        {
            PasswordOkButton.IsEnabled = false;
            string password = AdminPasswordBox.Password;
            string mode = (PasswordOkButton.Tag as string) ?? "UnlockAdmin";

            try
            {
                if (mode == "DeleteTeam")
                {
                    if (string.IsNullOrWhiteSpace(password)) { ShowInfoAlert("Error", "Password required."); return; }
                    string email = _firebaseAuthRestClient.Email ?? "";

                    // This will now clear old headers and re-authenticate correctly
                    bool auth = await _firebaseAuthRestClient.SignInWithEmailPassword(email, password);
                    if (!auth) { ShowInfoAlert("Failed", "Incorrect password."); return; }

                    // Use the dedicated method which handles tokens automatically
                    await _firebaseAuthRestClient.DeleteTeam(_currentTeam!.Id);

                    HideAllModals();
                    ShowInfoAlert("Success", "Team deleted.");
                    await PostAuthenticationFlow();
                }
                else
                {
                    bool success = await _firebaseAuthRestClient.VerifyAdminAsync();
                    if (success) { _isAdminUnlocked = true; HideModal(PasswordPromptModal); UpdateAdminControlsState(); ShowInfoAlert("Access Granted", "Settings unlocked."); }
                    else ShowInfoAlert("Access Denied", "Not authorized.");
                }
            }
            catch (Exception ex) { ShowInfoAlert("Error", ex.Message); }
            finally { PasswordOkButton.IsEnabled = true; PasswordOkButton.Tag = null; }
        }

        private void PasswordCancelButton_Click(object sender, RoutedEventArgs e) => HideModal(PasswordPromptModal);

        private void UnlockAdminButton_Click(object sender, RoutedEventArgs e)
        {
            AdminPasswordBox.Password = ""; PasswordPromptMessage.Text = "To access developer settings, please re-enter your login password:"; ShowModal(PasswordPromptModal); AdminPasswordBox.Focus();
        }

        private void UpdateAdminControlsState()
        {
            bool isDev = IsCurrentUserDeveloper();
            bool isTeamAdmin = _currentTeam?.AdminIds.Contains(_firebaseAuthRestClient.LocalId ?? "") ?? false;

            SmtpTab.Visibility = isDev ? Visibility.Visible : Visibility.Collapsed;
            UnlockAdminButton.Visibility = isDev ? Visibility.Visible : Visibility.Collapsed;
            if (isDev) { UnlockAdminButton.Content = "Unlock SMTP Settings"; }
            SmtpSettingsPanel.IsEnabled = isDev && _isAdminUnlocked;

            MembersTab.Visibility = isTeamAdmin ? Visibility.Visible : Visibility.Collapsed;
            ActivityLogTab.Visibility = isTeamAdmin ? Visibility.Visible : Visibility.Collapsed;
            ApplicationTab.Visibility = isTeamAdmin ? Visibility.Visible : Visibility.Collapsed;
            EmailRecipientsTab.Visibility = isTeamAdmin ? Visibility.Visible : Visibility.Collapsed;

            HeaderDeleteTeamButton.Visibility = isTeamAdmin ? Visibility.Visible : Visibility.Collapsed;

            AdminEmailSettingsPanel.IsEnabled = isTeamAdmin;
        }

        private bool IsCurrentUserDeveloper()
        {
            string? devEmail = AppSettingsManager.Config?.Developer?.DeveloperEmail;
            string? currentUserEmail = _firebaseAuthRestClient.Email;
            return !string.IsNullOrEmpty(devEmail) && devEmail.Equals(currentUserEmail, StringComparison.OrdinalIgnoreCase);
        }

        private async void AddEmailButton_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTeam == null) return;
            string newEmail = NewEmailTextBox.Text.Trim();
            if (string.IsNullOrWhiteSpace(newEmail) || !newEmail.Contains("@")) { ShowInfoAlert("Invalid Email", "Please enter a valid email address."); return; }
            try { await _firebaseAuthRestClient.AddEmailRecipient(_currentTeam.Id, newEmail); NewEmailTextBox.Clear(); }
            catch (Exception ex) { ShowInfoAlert("Database Error", $"Error adding email: {ex.Message}"); }
            finally { await LoadEmailRecipientsAsync(); }
        }

        private async void RemoveEmailButton_Click(object sender, RoutedEventArgs e)
        {
            if (_currentTeam == null || EmailListBox.SelectedItem is not string selectedEmail) return;
            try { await _firebaseAuthRestClient.RemoveEmailRecipient(_currentTeam.Id, selectedEmail); }
            catch (Exception ex) { ShowInfoAlert("Database Error", $"Error removing email: {ex.Message}"); }
            finally { await LoadEmailRecipientsAsync(); }
        }

        private void LoadNotificationSettings() { try { if (File.Exists(_settingsFilePath)) { _notificationSettings = JsonSerializer.Deserialize<NotificationSettings>(File.ReadAllText(_settingsFilePath)) ?? new(); } } catch (Exception ex) { Console.WriteLine($"Could not load notification settings: {ex.Message}"); _notificationSettings = new(); } }

        private void LoadNotificationSettingsIntoUI()
        {
            NotificationIntervalTextBox.Text = _notificationSettings.NotificationIntervalMinutes.ToString();
            NotificationVisibilityTextBox.Text = _notificationSettings.NotificationVisibilitySeconds.ToString();
            SnoozeDurationTextBox.Text = _notificationSettings.SnoozeDurationMinutes.ToString();
            EmailReminderDaysTextBox.Text = _notificationSettings.EmailReminderDays.ToString();
            EmailReminderFrequencyTextBox.Text = _notificationSettings.EmailReminderFrequencyDays.ToString();
            EnableEmailNotificationsCheckBox.IsChecked = _notificationSettings.EnableEmailNotifications;
            EmailOnUpdateCheckBox.IsChecked = _notificationSettings.EmailOnUpdate;
            EmailOnDeleteCheckBox.IsChecked = _notificationSettings.EmailOnDelete;
            EmailOnReminderCheckBox.IsChecked = _notificationSettings.EmailReminderOn;
            UpdateAdminControlsState();
        }

        private void EnableEmailNotificationsCheckBox_Click(object sender, RoutedEventArgs e)
        {
            bool isEnabled = EnableEmailNotificationsCheckBox.IsChecked ?? false;
            if (isEnabled) { EmailOnUpdateCheckBox.IsChecked = true; EmailOnDeleteCheckBox.IsChecked = true; EmailOnReminderCheckBox.IsChecked = true; }
            UpdateEmailCheckboxesState(); ShowEmailConfirmation();
        }

        private void UpdateEmailCheckboxesState()
        {
            bool isEnabled = EnableEmailNotificationsCheckBox.IsChecked ?? false;
            EmailReminderDaysTextBox.IsEnabled = isEnabled; EmailReminderFrequencyTextBox.IsEnabled = isEnabled;
            EmailOnUpdateCheckBox.IsEnabled = isEnabled; EmailOnDeleteCheckBox.IsEnabled = isEnabled; EmailOnReminderCheckBox.IsEnabled = isEnabled;
        }

        private void EmailSetting_Toggled(object sender, RoutedEventArgs e) => ShowEmailConfirmation();
        private void ShowEmailConfirmation() => ShowToast("Preference Changed", "Remember to save settings to apply changes.", ToastType.Warning);

        private async Task SendNotificationEmailAsync(string subject, string body)
        {
            if (!_notificationSettings.EnableEmailNotifications || _currentTeam == null) return;
            try { await _firebaseAuthRestClient.SendNotificationEmail(_currentTeam.Id, subject, body); Dispatcher.Invoke(() => ShowToast("Email Sent", "A notification email has been sent successfully.")); }
            catch (Exception ex) { ShowInfoAlert("Email Error", $"Failed to send email: {ex.Message}"); Debug.WriteLine($"EMAIL SEND FAILED: {ex}"); }
        }

        private async Task<EmailSettings?> LoadEmailSettingsAsync()
        {
            if (_currentTeam == null) return null;
            try
            {
                var settings = await _firebaseAuthRestClient.GetEmailSettings(_currentTeam.Id);
                if (settings != null)
                {
                    SmtpServerTextBox.Text = settings.SmtpServer;
                    SmtpPortTextBox.Text = settings.SmtpPort.ToString();
                    SmtpUsernameTextBox.Text = settings.Username;
                    SmtpFromAddressTextBox.Text = settings.FromAddress;

                    string decryptedPassword = SecureStorage.DecryptString(settings.Password);
                    SmtpPasswordBox.Password = decryptedPassword;
                    SmtpPasswordTextBox.Text = decryptedPassword;

                    return settings;
                }
            }
            catch (Exception ex) { ShowInfoAlert("Error", $"Could not load email settings: {ex.Message}"); }
            return null;
        }

        private async Task LoadEmailRecipientsAsync()
        {
            if (_currentTeam == null) { EmailListBox.ItemsSource = null; return; }
            try { var emails = await _firebaseAuthRestClient.GetEmailRecipients(_currentTeam.Id); EmailListBox.ItemsSource = emails; }
            catch (Exception ex) { ShowInfoAlert("Database Error", $"Error loading email list: {ex.Message}"); }
        }

        private void LoadUserSettings()
        {
            try
            {
                if (File.Exists(_userSettingsFilePath))
                {
                    string json = File.ReadAllText(_userSettingsFilePath); var settings = JsonSerializer.Deserialize<UserSettings>(json);
                    if (settings != null && !string.IsNullOrEmpty(settings.RememberedLogin)) { EmailTextBoxLogin.Text = settings.RememberedLogin; RememberMeCheckBox.IsChecked = true; }
                }
            }
            catch (Exception ex) { Debug.WriteLine($"Could not load user settings: {ex.Message}"); }
        }

        private void SaveUserSettings(UserSettings settings)
        {
            try { string json = JsonSerializer.Serialize(settings); File.WriteAllText(_userSettingsFilePath, json); }
            catch (Exception ex) { Debug.WriteLine($"Could not save user settings: {ex.Message}"); }
        }

        // ✅ UPDATED: Thread-safe update of team members collection
        private async Task LoadTeamMembersAsync()
        {
            // Clear on UI thread first
            Application.Current.Dispatcher.Invoke(() => _teamMembers.Clear());

            if (_currentTeam == null || string.IsNullOrEmpty(_firebaseAuthRestClient.LocalId)) return;

            try
            {
                var members = await _firebaseAuthRestClient.GetTeamMembers(_currentTeam.Id);

                // Update collection on UI thread
                Application.Current.Dispatcher.Invoke(() =>
                {
                    _teamMembers.Clear(); // Safety clear
                    if (members != null)
                    {
                        foreach (var member in members)
                        {
                            _teamMembers.Add(member);
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to load team members: {ex.Message}");
                // Optional: Re-throw or alert if strict error handling is desired
                throw;
            }
        }

        private async void PromoteUserButton_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is TeamMemberViewModel memberToPromote && _currentTeam != null)
            {
                try { await _firebaseAuthRestClient.UpdateUserRole(_currentTeam.Id, memberToPromote.UserId, true); await LoadTeamMembersAsync(); }
                catch (Exception ex) { ShowInfoAlert("Error", $"Failed to promote user: {ex.Message}"); }
            }
        }

        private async void DemoteAdminButton_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is TeamMemberViewModel adminToDemote && _currentTeam != null)
            {
                try { await _firebaseAuthRestClient.UpdateUserRole(_currentTeam.Id, adminToDemote.UserId, false); await LoadTeamMembersAsync(); }
                catch (Exception ex) { ShowInfoAlert("Error", $"Failed to demote admin: {ex.Message}"); }
            }
        }

        private void RemoveUserButton_Click(object sender, RoutedEventArgs e)
        {
            if ((sender as FrameworkElement)?.Tag is TeamMemberViewModel memberToRemove)
            {
                _memberToAction = memberToRemove; ActionConfirmTitle.Text = "Confirm Removal"; ActionConfirmMessage.Text = $"Are you sure you want to remove '{memberToRemove.DisplayName}' from the team?"; ShowModal(ActionConfirmModal);
            }
        }

        // --- EXPORT CSV LOGIC ---
        private void ExportCsvButton_Click(object sender, RoutedEventArgs e)
        {
            if (!_subscriptionsCollection.Any()) { ShowInfoAlert("No Data", "No subscriptions to export."); return; }
            var sfd = new SaveFileDialog { Filter = "CSV Files (*.csv)|*.csv", DefaultExt = "csv" };
            if (sfd.ShowDialog() != true) return;
            try
            {
                var csv = new StringBuilder();
                csv.AppendLine("Name,Category,Expiry Date,Cost,Billing Cycle,Notes");

                var list = _subscriptionsCollection;

                foreach (var sub in list)
                {
                    csv.AppendLine($"\"{sub.Name}\",\"{sub.Category}\",\"{sub.ExpiryDateUI:dd/MM/yyyy}\",\"{sub.Cost}\",\"{sub.BillingCycle}\",\"{sub.Notes}\"");
                }
                File.WriteAllText(sfd.FileName, csv.ToString()); ShowToast("Export Successful", $"Data saved to {sfd.FileName}");
            }
            catch (Exception ex) { ShowInfoAlert("Export Error", ex.Message); }
        }

        private void FilterRadioButton_Click(object sender, RoutedEventArgs e) { if (sender is RadioButton rb) { _currentStatusFilter = rb.Content.ToString() ?? "All"; _subscriptionsViewSource?.View.Refresh(); } }
        private void SearchTextBox_TextChanged(object sender, TextChangedEventArgs e) { if (sender is TextBox tb) { _searchText = tb.Text?.Trim() ?? string.Empty; _subscriptionsViewSource?.View.Refresh(); } }

        private void SortComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (SortComboBox.SelectedItem is ComboBoxItem cbi)
            {
                string selectedSort = cbi.Content?.ToString() ?? "Name";
                _currentSortProperty = selectedSort switch { "Name" => "Name", "Cost" => "Cost", "Expiry Date" => "ExpiryDateUI", _ => "Name" }; ApplySort();
            }
        }

        private void SortDirectionButton_Click(object sender, RoutedEventArgs e) { _currentSortDirection = _currentSortDirection == ListSortDirection.Ascending ? ListSortDirection.Descending : ListSortDirection.Ascending; ApplySort(); }
        #endregion

        private void UpdateAnalytics(List<Subscription> subscriptions)
        {
            if (subscriptions == null || !subscriptions.Any()) { CategorySpendingListView.ItemsSource = null; return; }
            var spendingByCategory = subscriptions.GroupBy(s => s.Category).Select(g => new { CategoryName = g.Key, Amount = g.Sum(s => s.MonthlyCost) * 12 }).OrderByDescending(x => x.Amount).ToList();
            CategorySpendingListView.ItemsSource = spendingByCategory;
        }

        private void ShowToast(string title, string message, ToastType type = ToastType.Success)
        {
            if (!Dispatcher.CheckAccess()) { Dispatcher.Invoke(() => ShowToast(title, message, type)); return; }
            ToastTitle.Text = title; ToastMessage.Text = message;
            string iconData; Brush iconBrush;
            switch (type)
            {
                case ToastType.Success:
                    iconData = "M12,2C6.48,2,2,6.48,2,12s4.48,10,10,10s10-4.48,10-10S17.52,2,12,2z M10,17l-5-5l1.41-1.41L10,14.17l7.59-7.59L19,8l-9,9z"; iconBrush = (Brush)FindResource("SuccessBrush"); break;
                case ToastType.Warning:
                    iconData = "M1,21H23L12,2L1,21z M13,18h-2v-2h2v2z M13,14h-2v-4h2v4z"; iconBrush = (Brush)FindResource("WarningBrush"); break;
                case ToastType.Error:
                    iconData = "M12,2C6.47,2,2,6.47,2,12s4.47,10,10,10s10-4.47,10-10S17.53,2,12,2z M17,15.59L15.59,17L12,13.41L8.41,17L7,15.59L10.59,12L7,8.41L8.41,7L12,10.59L15.59,7L17,8.41L13.41,12L17,15.59z"; iconBrush = (Brush)FindResource("ErrorBrush"); break;
                default: return;
            }
            ToastIcon.Data = Geometry.Parse(iconData); ToastIcon.Fill = iconBrush; ToastNotification.Visibility = Visibility.Visible;
            Storyboard sb = (Storyboard)this.FindResource("ShowToastAnimation"); sb.Begin(); _toastTimer.Start();
        }

        private void ToastTimer_Tick(object? sender, EventArgs e)
        {
            Storyboard sb = (Storyboard)this.FindResource("HideToastAnimation"); sb.Completed += (s, _) => ToastNotification.Visibility = Visibility.Collapsed; sb.Begin(); _toastTimer.Stop();
        }

        // ✅ UPDATED: Thread-safe update of activity log collection
        private async Task LoadActivityLogAsync()
        {
            // Clear on UI thread first
            Application.Current.Dispatcher.Invoke(() => _activityLog.Clear());

            if (_currentTeam == null) return;
            try
            {
                var logs = await _firebaseAuthRestClient.GetActivityLog(_currentTeam.Id);

                // Update collection on UI thread
                Application.Current.Dispatcher.Invoke(() =>
                {
                    if (logs != null)
                    {
                        foreach (var log in logs)
                        {
                            _activityLog.Add(log);
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"Failed to load activity log: {ex.Message}");
                throw;
            }
        }

        private void SyncStartupCheckbox() => StartupCheckBox.IsChecked = File.Exists(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Trackaroo.lnk"));

        private void InitializeNotifyIcon()
        {
            if (_notifyIcon != null) return;
            try
            {
                var icon = IconFromImageSource();
                if (icon == null) throw new Exception("Failed to convert window icon.");
                _notifyIcon = new NotifyIcon { Icon = icon, Visible = false, Text = "Trackaroo Subscription Manager" };
                _notifyIcon.DoubleClick += NotifyIcon_DoubleClick;
                var contextMenu = new System.Windows.Forms.ContextMenuStrip();
                contextMenu.Items.Add("Show", null, ShowMenuItem_Click);
                contextMenu.Items.Add("Exit", null, ExitMenuItem_Click);
                _notifyIcon.ContextMenuStrip = contextMenu;
            }
            catch (Exception ex) { _notifyIcon = null; MessageBox.Show($"Warning: Could not initialize tray icon.\n{ex.Message}", "Icon Error", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        private System.Drawing.Icon? IconFromImageSource()
        {
            try
            {
                Uri iconUri = new Uri("pack://application:,,,/logo.ico", UriKind.RelativeOrAbsolute);
                StreamResourceInfo streamInfo = Application.GetResourceStream(iconUri);
                if (streamInfo != null) { return new System.Drawing.Icon(streamInfo.Stream); }
            }
            catch (Exception ex) { Debug.WriteLine($"Failed to load icon from resources: {ex.Message}"); }
            return null;
        }

        private void NotifyIcon_DoubleClick(object? sender, EventArgs e) => ShowMainWindow();
        private void ShowMenuItem_Click(object? sender, EventArgs e) => ShowMainWindow();
        private void ExitMenuItem_Click(object? sender, EventArgs e) { _notifyIcon?.Dispose(); Application.Current.Shutdown(); }
        private void ShowMainWindow() { this.Show(); this.WindowState = WindowState.Normal; this.Activate(); if (_notifyIcon != null) _notifyIcon.Visible = false; }
        private void StartupCheckBox_Click(object sender, RoutedEventArgs e) => SetStartup(StartupCheckBox.IsChecked == true);
        private void SetStartup(bool enable)
        {
            try
            {
                string startupFolder = Environment.GetFolderPath(Environment.SpecialFolder.Startup);
                string shortcutPath = Path.Combine(startupFolder, "Trackaroo.lnk");
                if (enable)
                {
                    var exePath = Process.GetCurrentProcess().MainModule?.FileName;
                    if (string.IsNullOrEmpty(exePath)) { ShowInfoAlert("Error", "Could not determine application path for startup shortcut."); return; }
                    using (var shortcut = new ShellLink()) { shortcut.Target = exePath; shortcut.Arguments = "-background"; shortcut.Save(shortcutPath); }
                    ShowInfoAlert("Startup Enabled", "Trackaroo will now start with Windows.");
                }
                else if (File.Exists(shortcutPath)) { File.Delete(shortcutPath); ShowInfoAlert("Startup Disabled", "Trackaroo will no longer start with Windows."); }
            }
            catch (Exception ex) { ShowInfoAlert("Error", $"Failed to update startup settings: {ex.Message}"); }
        }

        private async void CheckForUpdates_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                ShowInfoAlert("Checking...", "Checking for the latest version...");
                var mgr = new UpdateManager(new GithubSource("https://github.com/dprathameshcreations/Trackaroo-App-Release.git", null, false));
                var newVersion = await mgr.CheckForUpdatesAsync();
                if (newVersion == null) { ShowInfoAlert("Up to Date", "You are already running the latest version of Trackaroo."); return; }
                var result = MessageBox.Show($"A new version ({newVersion.TargetFullRelease.Version}) is available. Would you like to download and install it now?", "Update Available", MessageBoxButton.YesNo, MessageBoxImage.Information);
                if (result == MessageBoxResult.Yes) { ShowInfoAlert("Downloading...", "Downloading update. The application will restart when complete."); await mgr.DownloadUpdatesAsync(newVersion); mgr.ApplyUpdatesAndRestart(newVersion); }
            }
            catch (Exception ex) { ShowInfoAlert("Update Error", "An error occurred while checking for updates: " + ex.Message); }
        }

        private void AnalyticsButton_Click(object sender, RoutedEventArgs e) { ShowModal(AnalyticsModal); }
        private void CloseAnalyticsModal_Click(object sender, RoutedEventArgs e) { HideModal(AnalyticsModal); }

        private void DeleteAccountButton_Click(object sender, RoutedEventArgs e) { ShowModal(DeleteAccountModal); }
        private void CancelDeleteAccountButton_Click(object sender, RoutedEventArgs e) { HideModal(DeleteAccountModal); DeleteEmailConfirmTextBox.Clear(); DeletePasswordConfirmBox.Clear(); }

        private async void ConfirmDeleteAccountButton_Click(object sender, RoutedEventArgs e)
        {
            string email = DeleteEmailConfirmTextBox.Text;
            string password = DeletePasswordConfirmBox.Password;
            if (string.IsNullOrWhiteSpace(email) || !email.Equals(_firebaseAuthRestClient.Email, StringComparison.OrdinalIgnoreCase))
            { ShowInfoAlert("Error", "The email address you entered does not match your account's email."); return; }
            if (string.IsNullOrWhiteSpace(password)) { ShowInfoAlert("Error", "Password cannot be empty."); return; }
            ConfirmDeleteAccountButton.IsEnabled = false;
            try
            {
                bool reauthenticated = await _firebaseAuthRestClient.SignInWithEmailPassword(email, password);
                if (!reauthenticated) { ShowInfoAlert("Authentication Failed", "The password you entered is incorrect. Account deletion cancelled."); return; }
                await _firebaseAuthRestClient.DeleteAccountAndCleanup();
                ShowInfoAlert("Account Deleted", "Your account and all associated data have been permanently deleted.");
                HideAllModals(); LogoutButton_Click(this, new RoutedEventArgs());
            }
            catch (Exception ex) { ShowInfoAlert("Error", $"An error occurred during account deletion: {ex.Message}"); }
            finally { ConfirmDeleteAccountButton.IsEnabled = true; DeleteEmailConfirmTextBox.Clear(); DeletePasswordConfirmBox.Clear(); }
        }

        public void StartInBackground() { if (_notifyIcon != null) { _notifyIcon.Visible = true; _notifyIcon.ShowBalloonTip(1000, "Trackaroo is running", "Your subscriptions are being monitored in the background.", System.Windows.Forms.ToolTipIcon.Info); } }

        protected override void OnClosing(CancelEventArgs e)
        {
            if (_notifyIcon != null)
            {
                e.Cancel = true;
                this.Hide();
                _notifyIcon.Visible = true;
                _notifyIcon.ShowBalloonTip(1000, "Trackaroo is running", "Your subscriptions are being monitored in the background.", System.Windows.Forms.ToolTipIcon.Info);
            }
            base.OnClosing(e);
        }
    }
}