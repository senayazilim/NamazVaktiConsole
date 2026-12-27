namespace NamazVaktiConsole;

public enum AccuracyMode
{
    DiyanetCompatible,
    AstronomicalPrecision,
}

public sealed record DailyPrayerTimes(
    DateOnly Date,
    HijriDate HijriDate,
    DateTime Fajr,
    DateTime Sunrise,
    DateTime? QiblaTime,
    DateTime Dhuhr,
    DateTime Asr,
    DateTime Maghrib,
    DateTime Isha,
    AccuracyMode Mode);

/// <summary>
/// NamazVakti Flutter/Dart uygulamamızdaki Diyanet Uyumlu (00:00 UT) ve Hassas
/// Astronomik (iteratif efemeris + ΔT + değişken güneş yarıçapı) hesaplama
/// motorunun birebir C# karşılığı.
/// </summary>
public static class DiyanetPrayerCalculator
{
    private const double StandardHorizonDeg = -50.0 / 60.0;
    private const double StandardRefractionDeg = 34.0 / 60.0;

    // Diyanet İşleri Başkanlığı fıkhî açıları ve temkin süreleri (dakika)
    private const double FajrAngleDeg = 18.0;
    private const double IshaAngleDeg = 17.0;
    private const int FajrTemkinMin = 0;
    private const int SunriseTemkinMin = -7;
    private const int DhuhrTemkinMin = 5;
    private const int AsrTemkinMin = 4;
    private const int MaghribTemkinMin = 7;
    private const int IshaTemkinMin = 0;

    public static DailyPrayerTimes Calculate(
        DateOnly date,
        double latitude,
        double longitude,
        double altitudeMeters = 0.0,
        int utcOffsetMinutes = 180,
        AccuracyMode mode = AccuracyMode.DiyanetCompatible,
        bool useAltitudeCorrection = false)
    {
        double jd0 = JulianDayAtMidnightUtc(date);
        double tzHours = utcOffsetMinutes / 60.0;

        double alt = useAltitudeCorrection ? Math.Max(0.0, altitudeMeters) : 0.0;
        double dipDeg = alt > 0.0 ? 0.0347 * Math.Sqrt(alt) : 0.0;

        double transitHours;
        double sunriseHours;
        double sunsetHours;
        double? fajrHours;
        double? ishaHours;
        double asrHours;

        if (mode == AccuracyMode.AstronomicalPrecision)
        {
            double deltaTDays = EstimateDeltaTSeconds(date.Year + (date.Month - 0.5) / 12.0) / 86400.0;

            transitHours = ComputeIterativeTransit(jd0, longitude, tzHours, deltaTDays);

            sunriseHours = ComputeIterativeHorizonEvent(
                jd0, latitude, longitude, tzHours, dipDeg, deltaTDays, true, transitHours - 6.0)
                ?? (transitHours - 6.0);
            sunsetHours = ComputeIterativeHorizonEvent(
                jd0, latitude, longitude, tzHours, dipDeg, deltaTDays, false, transitHours + 6.0)
                ?? (transitHours + 6.0);

            fajrHours = ComputeIterativeFixedAltEvent(
                jd0, latitude, longitude, tzHours, -FajrAngleDeg, deltaTDays, true, sunriseHours - 1.5);
            ishaHours = ComputeIterativeFixedAltEvent(
                jd0, latitude, longitude, tzHours, -IshaAngleDeg, deltaTDays, false, sunsetHours + 1.5);

            asrHours = ComputeIterativeAsr(
                jd0, latitude, longitude, tzHours, deltaTDays, transitHours + 3.5);
        }
        else
        {
            double horizonAltDeg = StandardHorizonDeg - dipDeg;
            var sun0 = SolarCoordinatesExactRa(jd0);
            transitHours = 12.0 + tzHours - longitude / 15.0 - sun0.EquationOfTimeMinutes / 60.0;

            double? sunriseHa = HourAngleInHours(latitude, sun0.DeclinationDeg, horizonAltDeg);
            sunriseHours = sunriseHa.HasValue ? transitHours - sunriseHa.Value : transitHours - 6.0;
            sunsetHours = sunriseHa.HasValue ? transitHours + sunriseHa.Value : transitHours + 6.0;

            double? fajrHa = HourAngleInHours(latitude, sun0.DeclinationDeg, -FajrAngleDeg);
            double? ishaHa = HourAngleInHours(latitude, sun0.DeclinationDeg, -IshaAngleDeg);
            fajrHours = fajrHa.HasValue ? transitHours - fajrHa.Value : null;
            ishaHours = ishaHa.HasValue ? transitHours + ishaHa.Value : null;

            double zenithDiffRad = DegToRad(Math.Abs(latitude - sun0.DeclinationDeg));
            double asrAltDeg = RadToDeg(Math.Atan(1.0 / (1.0 + Math.Tan(zenithDiffRad))));
            double? asrHa = HourAngleInHours(latitude, sun0.DeclinationDeg, asrAltDeg);
            asrHours = asrHa.HasValue ? transitHours + asrHa.Value : transitHours + 3.0;
        }

        // İleri enlem güvenlik kuralı (şer'î gecenin 1/3'ü)
        double nightDurationHours = (24.0 - sunsetHours) + sunriseHours;
        if (!fajrHours.HasValue || fajrHours.Value > sunriseHours)
        {
            double maxPortion = nightDurationHours * (FajrAngleDeg / 60.0);
            fajrHours = sunriseHours - Math.Min(maxPortion, nightDurationHours / 3.0);
        }

        if (!ishaHours.HasValue || ishaHours.Value < sunsetHours)
        {
            double maxPortion = nightDurationHours * (IshaAngleDeg / 60.0);
            ishaHours = sunsetHours + Math.Min(maxPortion, nightDurationHours / 3.0);
        }

        // Kıble Saati ("Qibla Time")
        double qiblaBearing = QiblaCalculator.Calculate(latitude, longitude).BearingDegrees;
        double? qiblaHours = ComputeQiblaTimeHours(
            jd0, latitude, longitude, tzHours, qiblaBearing, sunriseHours, sunsetHours, transitHours);

        bool keepSeconds = mode == AccuracyMode.AstronomicalPrecision;
        DateTime ToDateTime(double hours) => keepSeconds
            ? HoursToExactSecondDateTime(date, hours)
            : HoursToRoundedMinuteDateTime(date, hours);

        return new DailyPrayerTimes(
            Date: date,
            HijriDate: HijriCalendarCalculator.FromGregorian(date),
            Fajr: ToDateTime(fajrHours.Value + FajrTemkinMin / 60.0),
            Sunrise: ToDateTime(sunriseHours + SunriseTemkinMin / 60.0),
            QiblaTime: qiblaHours.HasValue ? ToDateTime(qiblaHours.Value) : null,
            Dhuhr: ToDateTime(transitHours + DhuhrTemkinMin / 60.0),
            Asr: ToDateTime(asrHours + AsrTemkinMin / 60.0),
            Maghrib: ToDateTime(sunsetHours + MaghribTemkinMin / 60.0),
            Isha: ToDateTime(ishaHours.Value + IshaTemkinMin / 60.0),
            Mode: mode);
    }

    private static double ComputeIterativeTransit(double jd0, double lonDeg, double tzHours, double deltaTDays)
    {
        double localHours = 12.0 + tzHours - lonDeg / 15.0;
        for (int i = 0; i < 3; i++)
        {
            double utDays = (localHours - tzHours) / 24.0;
            var sun = SolarCoordinatesExactRa(jd0 + utDays + deltaTDays);
            localHours = 12.0 + tzHours - lonDeg / 15.0 - sun.EquationOfTimeMinutes / 60.0;
        }

        return localHours;
    }

    private static double? ComputeIterativeHorizonEvent(
        double jd0, double latDeg, double lonDeg, double tzHours,
        double dipDeg, double deltaTDays, bool isMorning, double initialGuessHours)
    {
        double localHours = initialGuessHours;
        for (int i = 0; i < 4; i++)
        {
            double utDays = (localHours - tzHours) / 24.0;
            var sun = SolarCoordinatesExactRa(jd0 + utDays + deltaTDays);
            double transit = 12.0 + tzHours - lonDeg / 15.0 - sun.EquationOfTimeMinutes / 60.0;
            double altDeg = -(StandardRefractionDeg + sun.SemiDiameterDeg) - dipDeg;
            double? ha = HourAngleInHours(latDeg, sun.DeclinationDeg, altDeg);
            if (!ha.HasValue) return null;
            localHours = isMorning ? transit - ha.Value : transit + ha.Value;
        }

        return localHours;
    }

    private static double? ComputeIterativeFixedAltEvent(
        double jd0, double latDeg, double lonDeg, double tzHours,
        double altitudeDeg, double deltaTDays, bool isMorning, double initialGuessHours)
    {
        double localHours = initialGuessHours;
        for (int i = 0; i < 4; i++)
        {
            double utDays = (localHours - tzHours) / 24.0;
            var sun = SolarCoordinatesExactRa(jd0 + utDays + deltaTDays);
            double transit = 12.0 + tzHours - lonDeg / 15.0 - sun.EquationOfTimeMinutes / 60.0;
            double? ha = HourAngleInHours(latDeg, sun.DeclinationDeg, altitudeDeg);
            if (!ha.HasValue) return null;
            localHours = isMorning ? transit - ha.Value : transit + ha.Value;
        }

        return localHours;
    }

    private static double ComputeIterativeAsr(
        double jd0, double latDeg, double lonDeg, double tzHours,
        double deltaTDays, double initialGuessHours)
    {
        double localHours = initialGuessHours;
        for (int i = 0; i < 4; i++)
        {
            double utDays = (localHours - tzHours) / 24.0;
            var sun = SolarCoordinatesExactRa(jd0 + utDays + deltaTDays);
            double transit = 12.0 + tzHours - lonDeg / 15.0 - sun.EquationOfTimeMinutes / 60.0;
            double zenithDiffRad = DegToRad(Math.Abs(latDeg - sun.DeclinationDeg));
            double asrAltDeg = RadToDeg(Math.Atan(1.0 / (1.0 + Math.Tan(zenithDiffRad))));
            double? ha = HourAngleInHours(latDeg, sun.DeclinationDeg, asrAltDeg);
            if (!ha.HasValue) return transit + 3.0;
            localHours = transit + ha.Value;
        }

        return localHours;
    }

    private static double? ComputeQiblaTimeHours(
        double jd0, double latDeg, double lonDeg, double tzHours,
        double qiblaBearingDeg, double sunriseHours, double sunsetHours, double transitHours)
    {
        double latRad = DegToRad(latDeg);
        double qRad = DegToRad(qiblaBearingDeg);
        double a = Math.Sin(latRad) * Math.Sin(qRad);
        double b = Math.Cos(qRad);
        double r = Math.Sqrt(a * a + b * b);
        if (r < 1e-10) return null;

        double psi = Math.Atan2(b, a);
        double guessHours = transitHours;

        for (int iter = 0; iter < 3; iter++)
        {
            double utDays = (guessHours - tzHours) / 24.0;
            var sun = SolarCoordinatesExactRa(jd0 + utDays);
            double decRad = DegToRad(sun.DeclinationDeg);
            double transit = 12.0 + tzHours - lonDeg / 15.0 - sun.EquationOfTimeMinutes / 60.0;

            double rhs = (Math.Cos(latRad) * Math.Tan(decRad) * Math.Sin(qRad)) / r;
            if (rhs is < -1.0 or > 1.0) return null;

            double acosVal = Math.Acos(rhs);
            double[] candidates = [acosVal - psi, -acosVal - psi];

            double? bestLocalHours = null;
            foreach (double rawH in candidates)
            {
                double h = rawH % (2.0 * Math.PI);
                if (h > Math.PI) h -= 2.0 * Math.PI;
                if (h < -Math.PI) h += 2.0 * Math.PI;

                double east = -Math.Cos(decRad) * Math.Sin(h);
                double north = Math.Sin(decRad) * Math.Cos(latRad)
                    - Math.Cos(decRad) * Math.Sin(latRad) * Math.Cos(h);
                double sunAzDeg = (RadToDeg(Math.Atan2(east, north)) + 360.0) % 360.0;
                double azDiff = ((sunAzDeg - qiblaBearingDeg + 540.0) % 360.0 + 360.0) % 360.0 - 180.0;
                if (Math.Abs(azDiff) > 2.0) continue;

                double localHours = transit + RadToDeg(h) / 15.0;
                if (localHours >= sunriseHours && localHours <= sunsetHours)
                {
                    bestLocalHours = localHours;
                    break;
                }
            }

            if (!bestLocalHours.HasValue) return null;
            guessHours = bestLocalHours.Value;
        }

        return guessHours;
    }

    private static double? HourAngleInHours(double latDeg, double declinationDeg, double altitudeDeg)
    {
        double latRad = DegToRad(latDeg);
        double decRad = DegToRad(declinationDeg);
        double altRad = DegToRad(altitudeDeg);

        double numerator = Math.Sin(altRad) - Math.Sin(latRad) * Math.Sin(decRad);
        double denominator = Math.Cos(latRad) * Math.Cos(decRad);
        if (Math.Abs(denominator) < 1e-10) return null;

        double cosH = numerator / denominator;
        if (cosH is < -1.0 or > 1.0) return null;

        return RadToDeg(Math.Acos(cosH)) / 15.0;
    }

    private static (double DeclinationDeg, double EquationOfTimeMinutes, double SemiDiameterDeg)
        SolarCoordinatesExactRa(double jd)
    {
        double t = (jd - 2451545.0) / 36525.0;
        double t2 = t * t;

        double l0 = NormalizeDegrees(280.4664567 + 36000.76982779 * t + 0.0003032028 * t2);
        double m = NormalizeDegrees(357.5291092 + 35999.0502909 * t - 0.0001536 * t2);
        double mRad = DegToRad(m);
        double e = 0.016708634 - 0.000042037 * t - 0.0000001267 * t2;

        double c = (1.914602 - 0.004817 * t - 0.000014 * t2) * Math.Sin(mRad)
            + (0.019993 - 0.000101 * t) * Math.Sin(2.0 * mRad)
            + 0.000289 * Math.Sin(3.0 * mRad);

        double sunTrueLong = l0 + c;
        double trueAnomalyRad = DegToRad(m + c);
        double rAu = (1.000001018 * (1.0 - e * e)) / (1.0 + e * Math.Cos(trueAnomalyRad));
        double semiDiameterDeg = (959.63 / rAu) / 3600.0;

        double omega = DegToRad(125.04 - 1934.136 * t);
        double l0Rad = DegToRad(l0);

        double dPsiDeg = (-17.20 * Math.Sin(omega) - 1.32 * Math.Sin(2.0 * l0Rad)) / 3600.0;
        double dEpsDeg = (9.20 * Math.Cos(omega) + 0.57 * Math.Cos(2.0 * l0Rad)) / 3600.0;

        double lambda = DegToRad(sunTrueLong - 0.00569 - 0.00478 * Math.Sin(omega));

        double eps0Arcsec = 21.448 - t * (46.8150 + t * (0.00059 - t * 0.001813));
        double eps0Deg = 23.0 + (26.0 + eps0Arcsec / 60.0) / 60.0;
        double epsRad = DegToRad(eps0Deg + dEpsDeg);

        double declinationDeg = RadToDeg(Math.Asin(Math.Sin(epsRad) * Math.Sin(lambda)));
        double alphaDeg = NormalizeDegrees(
            RadToDeg(Math.Atan2(Math.Cos(epsRad) * Math.Sin(lambda), Math.Cos(lambda))));

        double eotDeg = l0 - 0.0057183 - alphaDeg + dPsiDeg * Math.Cos(epsRad);
        eotDeg = ((eotDeg + 180.0) % 360.0 + 360.0) % 360.0 - 180.0;

        return (declinationDeg, eotDeg * 4.0, semiDiameterDeg);
    }

    private static double EstimateDeltaTSeconds(double decimalYear)
    {
        double t = decimalYear - 2000.0;
        return 62.92 + 0.32217 * t + 0.005589 * t * t;
    }

    private static double JulianDayAtMidnightUtc(DateOnly date)
    {
        int y = date.Year;
        int m = date.Month;
        if (m <= 2)
        {
            y -= 1;
            m += 12;
        }

        int a = y / 100;
        int b = 2 - a + (a / 4);
        return Math.Floor(365.25 * (y + 4716))
            + Math.Floor(30.6001 * (m + 1))
            + date.Day + b - 1524.5;
    }

    private static DateTime HoursToRoundedMinuteDateTime(DateOnly baseDate, double hours)
    {
        int totalMinutes = (int)Math.Round(hours * 60.0, MidpointRounding.AwayFromZero);
        return new DateTime(baseDate.Year, baseDate.Month, baseDate.Day).AddMinutes(totalMinutes);
    }

    private static DateTime HoursToExactSecondDateTime(DateOnly baseDate, double hours)
    {
        int totalSeconds = (int)Math.Round(hours * 3600.0, MidpointRounding.AwayFromZero);
        return new DateTime(baseDate.Year, baseDate.Month, baseDate.Day).AddSeconds(totalSeconds);
    }

    private static double NormalizeDegrees(double angle)
    {
        double res = angle % 360.0;
        return res < 0 ? res + 360.0 : res;
    }

    private static double DegToRad(double deg) => deg * Math.PI / 180.0;
    private static double RadToDeg(double rad) => rad * 180.0 / Math.PI;
}
