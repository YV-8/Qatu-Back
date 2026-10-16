using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Bussiness.Interfaces;
using qatu_Backend.Domain.Interfaces;

namespace qatu_Backend.Bussiness.Services
{
    public class WeatherForecastService : IWeatherForecastService
    {
        private readonly IWeatherForecastRepository _weatherForecastRepository;
        public WeatherForecastService(IWeatherForecastRepository weatherForecastRepository)
        {
            _weatherForecastRepository = weatherForecastRepository;
        }
        public async Task<List<WeatherForecastDto>> GetAllAsync()
        {
            var weatherForecasts = await _weatherForecastRepository.GetAllAsync();

            return weatherForecasts.Select(u => new WeatherForecastDto
            {
                Date = u.Date,
                TemperatureC = u.TemperatureC,
                TemperatureF = u.TemperatureF,
                Summary = u.Summary
            }).ToList();
        }
    }
}
