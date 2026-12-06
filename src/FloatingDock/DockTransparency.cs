namespace FloatingDock;

internal sealed partial class DockForm
{
    private readonly record struct CapsuleGeometry(Rectangle Bounds, Region? Contour, bool Included);
    private (CapsuleGeometry Search, CapsuleGeometry Apps, CapsuleGeometry System)? capsuleGeometry;
    private bool updatingCapsuleRegion;

    private void InitializeCapsuleRegion()
    {
        dockLayout.Layout += CapsuleLayoutChanged;
        VisibleChanged += CapsuleShapeChanged;
        foreach (var capsule in new[] { searchZone, row, systemZone })
        {
            capsule.LocationChanged += CapsuleShapeChanged;
            capsule.RegionChanged += CapsuleShapeChanged;
            capsule.VisibleChanged += CapsuleShapeChanged;
        }
    }

    private void CapsuleLayoutChanged(object? sender, LayoutEventArgs e) => UpdateCapsuleRegion();
    private void CapsuleShapeChanged(object? sender, EventArgs e) => UpdateCapsuleRegion();

    private void UpdateCapsuleRegion()
    {
        if (!IsHandleCreated || Disposing || IsDisposed || stopping || updatingCapsuleRegion) return;
        CapsuleGeometry Geometry(DockCapsule capsule) => new(
            new Rectangle(capsule.Left + dockLayout.Left, capsule.Top + dockLayout.Top,
                capsule.Width, capsule.Height), capsule.Region,
            capsule.Parent == dockLayout && capsule.Visible && capsule.Region != null);
        var geometry = (Geometry(searchZone), Geometry(row), Geometry(systemZone));
        if (capsuleGeometry == geometry) return;

        // Reuse the actual child contours, including their existing pixel rounding.
        // The borderless form's client and window origins coincide. A window region
        // removes both drawing and mouse interception outside these three islands.
        var next = new Region();
        next.MakeEmpty();
        Include(geometry.Item1);
        Include(geometry.Item2);
        Include(geometry.Item3);
        void Include(CapsuleGeometry shape)
        {
            if (!shape.Included) return;
            using var contour = shape.Contour!.Clone();
            contour.Translate(shape.Bounds.Left, shape.Bounds.Top);
            next.Union(contour);
        }

        updatingCapsuleRegion = true;
        try
        {
            // WinForms disposes the previous managed Region and transfers the new
            // native HRGN to Windows. Contour identity matters: resize/layout events
            // can arrive before a capsule replaces its old rounded region.
            Region = next;
            capsuleGeometry = geometry;
        }
        finally { updatingCapsuleRegion = false; }
    }

    private void DisposeCapsuleRegion()
    {
        dockLayout.Layout -= CapsuleLayoutChanged;
        VisibleChanged -= CapsuleShapeChanged;
        foreach (var capsule in new[] { searchZone, row, systemZone })
        {
            capsule.LocationChanged -= CapsuleShapeChanged;
            capsule.RegionChanged -= CapsuleShapeChanged;
            capsule.VisibleChanged -= CapsuleShapeChanged;
        }
        Region = null;
        capsuleGeometry = null;
    }
}
