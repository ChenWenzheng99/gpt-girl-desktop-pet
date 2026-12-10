using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

internal sealed class FanSlot
{
    internal double Angle;
    internal double Radius;
    internal double HalfSweep;

    internal Point Center { get { return new Point(Radius * Math.Cos(Angle), Radius * Math.Sin(Angle)); } }

    internal Rect Bounds(double diameter)
    {
        double outer = Radius + diameter / 2;
        double inner = Radius - diameter / 2;
        double start = Angle - HalfSweep;
        double end = Angle + HalfSweep;
        var bounds = new Rect(Polar(start, inner), Polar(start, outer));
        bounds.Union(Polar(end, inner));
        bounds.Union(Polar(end, outer));
        double quadrant = Math.PI / 2;
        for (double axis = Math.Ceiling(start / quadrant) * quadrant; axis < end; axis += quadrant)
            bounds.Union(Polar(axis, outer));
        return bounds;
    }

    private static Point Polar(double angle, double radius)
    {
        return new Point(radius * Math.Cos(angle), radius * Math.Sin(angle));
    }
}

internal sealed class FanMenuPlan
{
    private sealed class Arc
    {
        internal double Radius, Start, End, Step;
        internal int Capacity;
    }

    internal readonly int Direction;
    internal readonly double Diameter;
    internal readonly IList<FanSlot> Slots;
    internal readonly Rect Bounds;

    private FanMenuPlan(int direction, double diameter, IList<FanSlot> slots)
    {
        Direction = direction;
        Diameter = diameter;
        Slots = slots;
        Rect bounds = Rect.Empty;
        foreach (FanSlot slot in slots)
            bounds.Union(slot.Bounds(diameter));
        if (!bounds.IsEmpty)
            bounds.Inflate(EdgePadding(diameter), EdgePadding(diameter));
        Bounds = bounds.IsEmpty ? new Rect(0, 0, 1, 1) : bounds;
    }

    internal static double Gap(double diameter) { return Math.Min(2.6, diameter * 0.064); }
    private static double EdgePadding(double diameter) { return Math.Min(2, diameter * 0.15); }

    internal static FanMenuPlan Create(int count, MenuPreferences prefs, Rect room, double clearance)
    {
        int near = -room.Left >= room.Right ? -1 : 1;
        int first = prefs.Side == FanSide.Automatic ? near : prefs.Side == FanSide.Left ? -1 : 1;
        var sides = new[] { first, -first };
        if (count == 0) return new FanMenuPlan(first, prefs.FanSize, new FanSlot[0]);

        double comfortable = Math.Max(24, prefs.FanSize * 0.68);
        foreach (int direction in sides)
        {
            FanMenuPlan visible = TrySizes(count, direction, prefs.FanSize, comfortable, room, clearance);
            if (visible != null) return visible;
        }
        foreach (int direction in sides)
        {
            FanMenuPlan compact = TrySizes(count, direction, comfortable, 3, room, clearance);
            if (compact != null) return compact;
        }

        // On unusually small work areas, reduce the space reserved around the sprite before fitting again.
        double sideRoom = Math.Max(-room.Left, room.Right);
        double space = Math.Min(clearance, Math.Max(0, sideRoom * 0.30));
        FanMenuPlan fitted = TrySizes(count, near, comfortable, 1, room, space);
        if (fitted != null) return fitted;

        // A virtual work area keeps even very large shortcut collections in one fan.
        var virtualRoom = new Rect(-500 - count * 10, -800, 1000 + count * 20, 1600);
        return TrySizes(count, near, comfortable, 1, virtualRoom, space);
    }

    private static FanMenuPlan TrySizes(int count, int direction, double largest, double smallest, Rect room, double clearance)
    {
        for (double diameter = largest; ; diameter = Math.Max(smallest, diameter * 0.89))
        {
            FanMenuPlan result = TryDiameter(count, direction, diameter, room, clearance);
            if (result != null || diameter <= smallest) return result;
        }
    }

    private static FanMenuPlan TryDiameter(int count, int direction, double diameter, Rect room, double clearance)
    {
        double edge = EdgePadding(diameter);
        double innerLimit = clearance + edge;
        double outerLimit = (direction < 0 ? -room.Left : room.Right) - edge;
        double minY = room.Top + edge;
        double maxY = room.Bottom - edge;
        if (outerLimit - innerLimit < diameter || maxY < minY) return null;
        double pitch = diameter + Gap(diameter);
        double depth = diameter / 2;

        List<Arc> best = null;
        for (int variant = 0; variant < 4; variant++)
        {
            var arcs = new List<Arc>();
            int found = 0;
            double offset = variant * pitch / 4;
            for (double radius = innerLimit + depth + offset; radius + depth <= outerLimit && found < count; radius += pitch)
            {
                double inner = radius - depth;
                double outer = radius + depth;
                if (minY > inner || maxY < -inner) continue;
                double horizontal = Math.Acos(Clamp(innerLimit / inner));
                double halfSweep = Math.Asin(Math.Min(1, pitch / (2 * radius)));
                // Leave room for the entire sector around each button center.
                double start = Math.Max(-horizontal, Math.Asin(Clamp(minY / (minY < 0 ? outer : inner)))) + halfSweep;
                double end = Math.Min(horizontal, Math.Asin(Clamp(maxY / (maxY > 0 ? outer : inner)))) - halfSweep;
                if (end < start) continue;
                double step = 2 * halfSweep;
                int capacity = 1 + (int)Math.Floor((end - start) / step);
                arcs.Add(new Arc { Radius = radius, Start = start, End = end, Step = step, Capacity = capacity });
                found += capacity;
            }
            if (found >= count && (best == null || arcs.Last().Radius < best.Last().Radius))
                best = arcs;
        }
        if (best == null) return null;

        // Share entries across the visible rings so the outer arc has a useful group of buttons.
        var slots = new List<FanSlot>(count);
        int capacityLeft = best.Sum(arc => arc.Capacity);
        foreach (Arc arc in best)
        {
            int remaining = count - slots.Count;
            int allocation = (int)Math.Ceiling(remaining * (double)arc.Capacity / capacityLeft);
            allocation = Math.Min(remaining, Math.Min(arc.Capacity, allocation));
            capacityLeft -= arc.Capacity;
            for (int i = 0; i < allocation; i++)
            {
                double angle = (arc.Start + arc.End) / 2 + (i - (allocation - 1) / 2.0) * arc.Step;
                slots.Add(new FanSlot
                {
                    Angle = direction < 0 ? Math.PI - angle : angle, Radius = arc.Radius, HalfSweep = arc.Step / 2
                });
            }
        }
        return new FanMenuPlan(direction, diameter, slots);
    }

    private static double Clamp(double value) { return Math.Max(-1, Math.Min(1, value)); }
}
