namespace MatchingService.Domain.Strategies;

public static class GeoDistance
{
    public static double Between(double lat, double lng, double toLat, double toLng)
    {
        double Rad(double value) => value * Math.PI / 180;
        var a = Math.Pow(Math.Sin(Rad(toLat - lat) / 2), 2)
            + Math.Cos(Rad(lat)) * Math.Cos(Rad(toLat)) * Math.Pow(Math.Sin(Rad(toLng - lng) / 2), 2);
        return 6371 * 2 * Math.Asin(Math.Sqrt(Math.Clamp(a, 0, 1)));
    }

    public static string Geohash(double lat, double lng)
    {
        const string alphabet = "0123456789bcdefghjkmnpqrstuvwxyz";
        double latMin = -90, latMax = 90, lngMin = -180, lngMax = 180;
        var result = new System.Text.StringBuilder();
        int value = 0;
        for (int bit = 0; bit < 30; bit++)
        {
            bool longitude = bit % 2 == 0;
            double mid = longitude ? (lngMin + lngMax) / 2 : (latMin + latMax) / 2;
            bool upper = (longitude ? lng : lat) >= mid;
            value = (value << 1) | (upper ? 1 : 0);
            if (longitude) { if (upper) lngMin = mid; else lngMax = mid; }
            else { if (upper) latMin = mid; else latMax = mid; }
            if (bit % 5 == 4) { result.Append(alphabet[value]); value = 0; }
        }
        return result.ToString();
    }
}
