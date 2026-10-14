using qatu_Backend.Domain.Entities;

namespace qatu_Backend.Domain.Interfaces
{
    public interface IWeatherForecastRepository
    {
        public Task<List<WeatherForecast>> GetAllAsync();
    }
}
