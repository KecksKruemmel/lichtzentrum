using System;

sealed class Feder
{
    public double At, To, Speed;
    readonly double pace, damp, close;

    public Feder(double time, double damp, double close)
    {
        pace = 2 * Math.PI / time;
        this.damp = damp;
        this.close = close;
    }

    public void Jump(double to) { At = To = to; Speed = 0; }

    public bool Step(double seconds, bool calm)
    {
        if (At == To && Speed == 0) return false;
        if (calm) { Jump(To); return true; }
        int parts = Math.Max(1, (int)Math.Ceiling(seconds * 480));
        double t = seconds / parts;
        for (int i = 0; i < parts; i++)
        {
            Speed += (pace * pace * (To - At) - 2 * damp * pace * Speed) * t;
            At += Speed * t;
        }
        if (Math.Abs(To - At) < close && Math.Abs(Speed) < close * 12) Jump(To);
        return true;
    }
}
