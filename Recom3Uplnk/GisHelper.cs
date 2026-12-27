using System;

namespace Recom3Uplnk
{
    public class GisHelper
    {
        //https://stackoverflow.com/questions/639695/how-to-convert-latitude-or-longitude-to-meters
        //https://en.wikipedia.org/wiki/Haversine_formula
        //Haversine_formula
        public static double Haversine(double lat1, double lon1, double lat2, double lon2)
        {  // generally used geo measurement function
            var R = 6378.137; // Radius of earth in KM
            var dLat = lat2 * Math.PI / 180 - lat1 * Math.PI / 180;
            var dLon = lon2 * Math.PI / 180 - lon1 * Math.PI / 180;
            var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
            Math.Cos(lat1 * Math.PI / 180) * Math.Cos(lat2 * Math.PI / 180) *
            Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            var c = 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));

            //c = 2 * Math.Asin(Math.Sqrt(a));
            var d = R * c;
            return d * 1000; // meters
        }
    }
}
