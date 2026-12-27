namespace NamazVaktiConsole;

public readonly record struct HijriDate(int Year, int Month, int Day)
{
    private static readonly string[] TurkishMonthNames =
    [
        "Muharrem",
        "Safer",
        "Rebiülevvel",
        "Rebiülahir",
        "Cemaziyelevvel",
        "Cemaziyelahir",
        "Recep",
        "Şaban",
        "Ramazan",
        "Şevval",
        "Zilkade",
        "Zilhicce",
    ];

    public string MonthName => TurkishMonthNames[Math.Clamp(Month - 1, 0, 11)];

    public bool IsEyyamiBiyd => Day is 13 or 14 or 15;

    public string Formatted => $"{Day} {MonthName} {Year}";

    public override string ToString() => Formatted;
}

/// <summary>
/// Diyanet İşleri Başkanlığı astronomik rü'yet-i hilâl kriteri (Jean Meeus
/// gerçek Ay–Güneş ictima anı + güneş batımında &gt;= 8° açısal uzaklık ve
/// &gt;= 5° toposentrik ufuk yüksekliği) ile çevrimdışı Hicri takvim motoru.
/// </summary>
public static class HijriCalendarCalculator
{
    private const double Deg2Rad = Math.PI / 180.0;
    private const double Rad2Deg = 180.0 / Math.PI;

    // Referans lunasyon: k = 327 -> 1 Muharrem 1448 (16 Haziran 2026)
    private const int AnchorLunationK = 327;
    private const int AnchorTotalMonths = 1448 * 12;

    private static readonly Dictionary<int, double> MonthStartJdCache = new();

    public static HijriDate FromGregorian(DateOnly date)
    {
        double jd = JulianDayAt0Ut(date.Year, date.Month, date.Day);

        int k = (int)Math.Round((jd - 2451550.09766) / 29.530588861, MidpointRounding.AwayFromZero);
        while (GetMonthStartJd(k) > jd) k--;
        while (GetMonthStartJd(k + 1) <= jd) k++;

        double startJd = GetMonthStartJd(k);
        int day = (int)Math.Round(jd - startJd, MidpointRounding.AwayFromZero) + 1;
        int totalMonths = AnchorTotalMonths + (k - AnchorLunationK);
        int year = totalMonths / 12;
        int month = (totalMonths % 12) + 1;

        return new HijriDate(year, month, day);
    }

    private static double GetMonthStartJd(int k)
    {
        if (MonthStartJdCache.TryGetValue(k, out double cached))
            return cached;

        double nmJd = TrueNewMoonJdUt(k);
        double nmDay0 = Math.Floor(nmJd - 0.5) + 0.5;
        double nmUtHours = (nmJd - nmDay0) * 24.0;
        double maxUtHours = nmUtHours < 12.0 ? 27.0 : 24.0;

        bool visible = false;
        int maxSteps = (int)Math.Round(maxUtHours * 2.0);
        for (int step = 0; step <= maxSteps; step++)
        {
            double jd = nmDay0 + (step * 0.5) / 24.0;
            if (jd <= nmJd) continue;

            var (sunRa, sunDec, moonRa, moonDec, elongationDeg) = SunMoonEquatorial(jd);
            if (elongationDeg < 8.0) continue;

            for (int latDeg = -50; latDeg <= 50; latDeg += 5)
            {
                double lat = latDeg * Deg2Rad;
                double cosH0 = (-Math.Sin(0.8333 * Deg2Rad) - Math.Sin(lat) * Math.Sin(sunDec))
                    / (Math.Cos(lat) * Math.Cos(sunDec));
                if (Math.Abs(cosH0) >= 1.0) continue;

                double h0 = Math.Acos(cosH0);
                double moonHourAngle = (sunRa + h0) - moonRa;
                double sinAlt = Math.Clamp(
                    Math.Sin(lat) * Math.Sin(moonDec) + Math.Cos(lat) * Math.Cos(moonDec) * Math.Cos(moonHourAngle),
                    -1.0,
                    1.0);
                double altRad = Math.Asin(sinAlt);
                double topoAltDeg = altRad * Rad2Deg - 0.95 * Math.Cos(altRad);
                if (topoAltDeg >= 5.0)
                {
                    visible = true;
                    break;
                }
            }

            if (visible) break;
        }

        double startJd = nmDay0 + (visible ? 1.0 : 2.0);
        MonthStartJdCache[k] = startJd;
        return startJd;
    }

    private static double TrueNewMoonJdUt(int k)
    {
        double t = k / 1236.85;
        double t2 = t * t;
        double t3 = t2 * t;
        double t4 = t3 * t;

        double jde = 2451550.09766
            + 29.530588861 * k
            + 0.00015437 * t2
            - 0.000000150 * t3
            + 0.00000000073 * t4;
        double e = 1.0 - 0.002516 * t - 0.0000074 * t2;
        double m = (2.5534 + 29.10535670 * k - 0.0000014 * t2 - 0.00000011 * t3) * Deg2Rad;
        double mp = (201.5643 + 385.81693528 * k + 0.0107582 * t2 + 0.00001238 * t3 - 0.000000058 * t4) * Deg2Rad;
        double f = (160.7108 + 390.67050284 * k - 0.0016118 * t2 - 0.00000227 * t3 + 0.000000011 * t4) * Deg2Rad;
        double om = (124.7746 - 1.56375588 * k + 0.0020672 * t2 + 0.00000215 * t3) * Deg2Rad;

        double corr = -0.40720 * Math.Sin(mp)
            + 0.17241 * e * Math.Sin(m)
            + 0.01608 * Math.Sin(2 * mp)
            + 0.01039 * Math.Sin(2 * f)
            + 0.00739 * e * Math.Sin(mp - m)
            - 0.00514 * e * Math.Sin(mp + m)
            + 0.00208 * e * e * Math.Sin(2 * m)
            - 0.00111 * Math.Sin(mp - 2 * f)
            - 0.00057 * Math.Sin(mp + 2 * f)
            + 0.00056 * e * Math.Sin(2 * mp + m)
            - 0.00042 * Math.Sin(3 * mp)
            + 0.00042 * e * Math.Sin(m + 2 * f)
            + 0.00038 * e * Math.Sin(m - 2 * f)
            - 0.00024 * e * Math.Sin(2 * mp - m)
            - 0.00017 * Math.Sin(om)
            - 0.00007 * Math.Sin(mp + 2 * m)
            + 0.00004 * Math.Sin(2 * mp - 2 * f)
            + 0.00004 * Math.Sin(3 * m)
            + 0.00003 * Math.Sin(mp + m - 2 * f)
            + 0.00003 * Math.Sin(2 * mp + 2 * f)
            - 0.00003 * Math.Sin(mp + m + 2 * f)
            + 0.00003 * Math.Sin(mp - m + 2 * f)
            - 0.00002 * Math.Sin(mp - m - 2 * f)
            - 0.00002 * Math.Sin(3 * mp + m)
            + 0.00002 * Math.Sin(4 * mp);

        return jde + corr - 0.0008;
    }

    private static (double SunRa, double SunDec, double MoonRa, double MoonDec, double ElongationDeg)
        SunMoonEquatorial(double jd)
    {
        double t = (jd - 2451545.0) / 36525.0;

        // Güneş
        double l0 = NormDeg(280.46646 + 36000.76983 * t);
        double msRad = NormDeg(357.52911 + 35999.05029 * t) * Deg2Rad;
        double cs = (1.914602 - 0.004817 * t) * Math.Sin(msRad) + 0.019993 * Math.Sin(2 * msRad);
        double sunLonRad = NormDeg(l0 + cs) * Deg2Rad;
        double eps = (23.439291 - 0.0130042 * t) * Deg2Rad;
        double sunRa = Math.Atan2(Math.Cos(eps) * Math.Sin(sunLonRad), Math.Cos(sunLonRad));
        double sunDec = Math.Asin(Math.Sin(eps) * Math.Sin(sunLonRad));

        // Ay
        double lp = NormDeg(218.3164477 + 481267.88123421 * t);
        double dRad = NormDeg(297.8501921 + 445267.1114034 * t) * Deg2Rad;
        double mmRad = NormDeg(134.9633964 + 477198.8675055 * t) * Deg2Rad;
        double fmRad = NormDeg(93.2720950 + 483202.0175233 * t) * Deg2Rad;

        double dLon = 6.288774 * Math.Sin(mmRad)
            + 1.274027 * Math.Sin(2 * dRad - mmRad)
            + 0.658314 * Math.Sin(2 * dRad)
            + 0.213618 * Math.Sin(2 * mmRad)
            - 0.185116 * Math.Sin(msRad)
            - 0.114332 * Math.Sin(2 * fmRad)
            + 0.058793 * Math.Sin(2 * dRad - 2 * mmRad)
            + 0.057066 * Math.Sin(2 * dRad - msRad - mmRad)
            + 0.053322 * Math.Sin(2 * dRad + mmRad)
            + 0.045758 * Math.Sin(2 * dRad - msRad);

        double dLat = 5.128122 * Math.Sin(fmRad)
            + 0.280602 * Math.Sin(mmRad + fmRad)
            + 0.277693 * Math.Sin(mmRad - fmRad)
            + 0.173237 * Math.Sin(2 * dRad - fmRad)
            + 0.055413 * Math.Sin(2 * dRad - mmRad + fmRad)
            + 0.046271 * Math.Sin(2 * dRad - mmRad - fmRad);

        double mLonRad = NormDeg(lp + dLon) * Deg2Rad;
        double mLatRad = dLat * Deg2Rad;

        double moonRa = Math.Atan2(
            Math.Sin(mLonRad) * Math.Cos(eps) - Math.Tan(mLatRad) * Math.Sin(eps),
            Math.Cos(mLonRad));
        double moonDec = Math.Asin(Math.Clamp(
            Math.Sin(mLatRad) * Math.Cos(eps) + Math.Cos(mLatRad) * Math.Sin(eps) * Math.Sin(mLonRad),
            -1.0,
            1.0));

        double cosElong = Math.Clamp(
            Math.Sin(sunDec) * Math.Sin(moonDec) + Math.Cos(sunDec) * Math.Cos(moonDec) * Math.Cos(moonRa - sunRa),
            -1.0,
            1.0);
        double elongationDeg = Math.Acos(cosElong) * Rad2Deg;

        return (sunRa, sunDec, moonRa, moonDec, elongationDeg);
    }

    private static double NormDeg(double deg)
    {
        double res = deg % 360.0;
        return res < 0 ? res + 360.0 : res;
    }

    private static double JulianDayAt0Ut(int year, int month, int day)
    {
        int y = year;
        int m = month;
        if (m <= 2)
        {
            y -= 1;
            m += 12;
        }

        int a = y / 100;
        int b = 2 - a + (a / 4);
        return Math.Floor(365.25 * (y + 4716))
            + Math.Floor(30.6001 * (m + 1))
            + day + b - 1524.5;
    }
}
