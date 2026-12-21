using System.ComponentModel;
using System.Runtime.CompilerServices;
using Microsoft.Management.Deployment;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;

namespace AsistenteWindows.Services;

/// <summary>Un programa con una versión más nueva, y su estado en la pantalla.</summary>
public sealed class AppUpdate(
    CatalogPackage package,
    string name,
    string id,
    string installedVersion,
    string availableVersion,
    string source,
    string? iconPath) : INotifyPropertyChanged
{
    private bool _isSelected;
    private bool _isLocked;
    private bool _isDone;
    private bool _isBusy;
    private bool _isIndeterminate;
    private double _progress;
    private string _status = "";
    private ImageSource? _icon;

    public event PropertyChangedEventHandler? PropertyChanged;

    internal CatalogPackage Package { get; } = package;
    public string Name { get; } = name;
    public string Id { get; } = id;
    public string InstalledVersion { get; } = installedVersion;
    public string AvailableVersion { get; } = availableVersion;
    public string Source { get; } = source;

    internal string? IconPath { get; } = iconPath;

    public ImageSource? Icon
    {
        get => _icon;
        set { Set(ref _icon, value); Notify(nameof(InitialsVisibility)); }
    }

    /// <summary>Las iniciales solo se ven cuando no hay icono.</summary>
    public Visibility InitialsVisibility => Icon is null ? Visibility.Visible : Visibility.Collapsed;

    public bool IsSelected { get => _isSelected; set => Set(ref _isSelected, value); }

    /// <summary>Bloquea la casilla mientras hay actualizaciones en curso.</summary>
    public bool IsLocked
    {
        get => _isLocked;
        set { Set(ref _isLocked, value); Notify(nameof(CanSelect)); }
    }

    /// <summary>Ya se actualizó: no se puede volver a elegir.</summary>
    public bool IsDone
    {
        get => _isDone;
        set { Set(ref _isDone, value); Notify(nameof(CanSelect)); }
    }

    public bool CanSelect => !IsLocked && !IsDone;

    public bool IsBusy { get => _isBusy; set => Set(ref _isBusy, value); }
    public bool IsIndeterminate { get => _isIndeterminate; set => Set(ref _isIndeterminate, value); }
    public double DownloadFraction { get => _progress; set => Set(ref _progress, value); }
    public string Status { get => _status; set => Set(ref _status, value); }

    private void Set<T>(ref T field, T value, [CallerMemberName] string property = "")
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return;
        }

        field = value;
        Notify(property);
    }

    private void Notify(string property)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(property));
}
