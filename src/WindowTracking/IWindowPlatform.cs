namespace WindowTracking;

internal interface IWindowPlatform
{
    nint GetForegroundWindow();
    nint GetOwner(nint window) => 0;
    IEnumerable<WindowCandidate> EnumerateCandidates(WaitHandle? stop = null);
}
