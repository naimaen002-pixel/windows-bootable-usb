namespace WindowsBootableUsb.Core;

public enum UsbOperationStage
{
    Inspecting,
    Validating,
    Formatting,
    CopyingFiles,
    SplittingWim,
    ConfiguringBoot,
    Completed
}

public sealed record UsbOperationProgress(UsbOperationStage Stage, double Percentage);
