
class Calculate
{
    double Degrad(double deg)
    {
        return deg * Math.PI / 180.0;
    }

    //https://qiita.com/Yuzu2yan/items/0f312954feeb3c83c70e
    //Haversine
    public double GetDistance(double lat1, double lon1, double lat2, double lon2)
    {
        const double R = 6371.0; // 地球半径 [km]
        double dLat = Degrad(lat2 - lat1);
        double dLon = Degrad(lon2 - lon1);

        lat1 = Degrad(lat1);
        lat2 = Degrad(lat2);

        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                   Math.Cos(lat1) * Math.Cos(lat2) *
                   Math.Sin(dLon / 2) * Math.Sin(dLon / 2);

        double c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));

        return R * c * 1000;//[m]
    }
}

