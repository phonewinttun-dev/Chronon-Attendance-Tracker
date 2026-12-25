using ACST.WebApp.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace ACST.WebApp.Components;

public partial class TimePicker
{
    private const int HoursPerPeriod = 12;

    private static readonly int[] Hours = [12, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11];
    private static readonly int[] Minutes = [0, 5, 10, 15, 20, 25, 30, 35, 40, 45, 50, 55];

    private ElementReference _toggleButton;
    private bool _isOpen;

    [Parameter] public TimeOnly Value { get; set; }
    [Parameter] public EventCallback<TimeOnly> ValueChanged { get; set; }
    [Parameter] public string? Id { get; set; }
    [Parameter] public string AriaLabel { get; set; } = "Time";
    [Parameter] public bool HasError { get; set; }

    /// <summary>Centres the popup on the screen. Use inside dialogs, which would otherwise cut it off.</summary>
    [Parameter] public bool IsCentered { get; set; }

    // Nullable so a cleared field arrives as null instead of midnight.
    private TimeOnly? TypedValue => Value;

    private bool IsAfternoon => Value.Hour >= HoursPerPeriod;

    private int SelectedHour => Value.Hour % HoursPerPeriod == 0 ? HoursPerPeriod : Value.Hour % HoursPerPeriod;

    protected override void OnInitialized() => DropdownCoordinator.OnAnyDropdownOpened += HandleOtherDropdownOpened;

    public void Dispose() => DropdownCoordinator.OnAnyDropdownOpened -= HandleOtherDropdownOpened;

    private static string GetOptionClass(bool isSelected) =>
        "touch-target h-8 text-xs font-mono font-bold rounded-md border-2 transition-colors cursor-pointer "
        + (isSelected ? "bg-primary text-black border-black shadow-neo-sm" : "border-transparent text-foreground hover:bg-primary hover:text-black");

    private void HandleOtherDropdownOpened(object source)
    {
        if (_isOpen && !ReferenceEquals(source, this))
        {
            _isOpen = false;
            StateHasChanged();
        }
    }

    private void Toggle()
    {
        _isOpen = !_isOpen;
        if (_isOpen)
        {
            DropdownCoordinator.NotifyOpened(this);
        }
    }

    private void Close() => _isOpen = false;

    private async Task HandleKeyDownAsync(KeyboardEventArgs e)
    {
        if (_isOpen && e.Key == "Escape")
        {
            Close();
            await _toggleButton.FocusAsync();
        }
    }

    private Task SetTypedValueAsync(TimeOnly? time) => time is null ? Task.CompletedTask : SetTimeAsync(time.Value);

    private Task SetTimeAsync(TimeOnly time) => ValueChanged.InvokeAsync(time);

    private Task SelectHourAsync(int hour) => SetTimeAsync(new TimeOnly((hour % HoursPerPeriod) + (IsAfternoon ? HoursPerPeriod : 0), Value.Minute));

    private Task SelectMinuteAsync(int minute) => SetTimeAsync(new TimeOnly(Value.Hour, minute));

    private Task SelectPeriodAsync(bool isAfternoon) => SetTimeAsync(new TimeOnly((Value.Hour % HoursPerPeriod) + (isAfternoon ? HoursPerPeriod : 0), Value.Minute));
}
