namespace qatu_Backend.Domain.Entities
{
    public class WeatherForecast
    {
        public DateOnly Date { get; set; }

        public int TemperatureC { get; set; }

        public int TemperatureF { get; set; }

        public string? Summary { get; set; }

        public WeatherForecast (DateOnly date , int temperatureC  , string? summary)
        {
            Date = date;
            TemperatureC = temperatureC;
            TemperatureF = 32 + (int)(TemperatureC / 0.5556);
            Summary = summary;
        }
    }
}
