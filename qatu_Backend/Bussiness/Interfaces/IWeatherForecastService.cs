using qatu_Backend.Bussiness.Dtos;
using qatu_Backend.Domain.Entities;

namespace qatu_Backend.Bussiness.Interfaces
{
    public interface IWeatherForecastService
    {
        Task<List<WeatherForecastDto>> GetAllAsync();
    }
}
