namespace NamazVaktiConsole;

public readonly record struct QiblaInfo(double BearingDegrees, double DistanceKm);

public static class QiblaCalculator
{
    public const double KaabaLatitude = 21.422487;
    public const double KaabaLongitude = 39.826206;
    public const double EarthRadiusKm = 6371.0088;

    public static QiblaInfo Calculate(double latitude, double longitude)
    {
        double lat1 = DegToRad(latitude);
        double lon1 = DegToRad(longitude);
        double lat2 = DegToRad(KaabaLatitude);
        double lon2 = DegToRad(KaabaLongitude);
        double dLon = lon2 - lon1;

        double y = Math.Sin(dLon) * Math.Cos(lat2);
        double x = Math.Cos(lat1) * Math.Sin(lat2) - Math.Sin(lat1) * Math.Cos(lat2) * Math.Cos(dLon);
        double bearing = (RadToDeg(Math.Atan2(y, x)) + 360.0) % 360.0;

        double dLat = lat2 - lat1;
        double a = Math.Pow(Math.Sin(dLat / 2.0), 2)
            + Math.Cos(lat1) * Math.Cos(lat2) * Math.Pow(Math.Sin(dLon / 2.0), 2);
        double c = 2.0 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1.0 - a));

        return new QiblaInfo(bearing, EarthRadiusKm * c);
    }

    private static double DegToRad(double deg) => deg * Math.PI / 180.0;
    private static double RadToDeg(double rad) => rad * 180.0 / Math.PI;
}
