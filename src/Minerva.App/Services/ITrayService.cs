namespace Minerva.App.Services;

public interface ITrayService
{
    void Initialize();
    void SetHealthState(bool hasWarning, bool hasCritical);
}
