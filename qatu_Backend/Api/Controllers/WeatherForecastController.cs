using Microsoft.AspNetCore.Mvc;
using qatu_Backend.Bussiness.Interfaces;

namespace qatu_Backend.Presentation.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class WeatherForecastController : ControllerBase
    {
        private IWeatherForecastService _weatherForecastService;
        public WeatherForecastController(IWeatherForecastService weatherForecastService) 
        {
            _weatherForecastService = weatherForecastService;
        }

        [HttpGet(Name = "GetWeatherForecast")]
        public async Task<IActionResult> Get()
        {
            return Ok( await _weatherForecastService.GetAllAsync());
        }
    }
}
