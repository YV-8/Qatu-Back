using qatu_Backend.Domain.Entities;
using qatu_Backend.Domain.Interfaces;

namespace qatu_Backend.DataAccess.Repositories
{
    public class WeatherForecastRepository : IWeatherForecastRepository
    {
        public async Task<List<WeatherForecast>> GetAllAsync()
        {
            string[] Summaries =
                [
                    "Freezing", "Bracing", "Chilly", "Cool", "Mild", "Warm", "Balmy", "Hot", "Sweltering", "Scorching"
                ];
            var weatherForecasts = Enumerable.Range(1, 5)
                .Select(index => new WeatherForecast(
                    DateOnly.FromDateTime(DateTime.Now.AddDays(index)),
                    Random.Shared.Next(-20, 55),
                    Summaries[Random.Shared.Next(Summaries.Length)]
                ))
                .ToList();

            return await Task.FromResult(weatherForecasts);
        }
    }
}
