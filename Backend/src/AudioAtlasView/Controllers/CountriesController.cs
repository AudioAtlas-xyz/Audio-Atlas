using AudioAtlasDomain.Geography;
using AudioAtlasInfrastructure.Database;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.OutputCaching;
using AudioAtlasInfrastructure.Repositories;
using Microsoft.EntityFrameworkCore;
using AudioAtlasApplication.Repositories;
using AudioAtlasApplication.Services;
using AudioAtlasDomain.Genres;

namespace AudioAtlasView.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class CountriesController : ControllerBase
    {
        private readonly ICountryRepository _countryRepository;
        private readonly ICountryService _countryService;
        
        /// <summary>
        /// Initialises a new instance of CountriesController class
        /// </summary>
        /// <param name="countryRepository"> Repository for retrieving country related data </param>
        /// <param name="countryService"> Service for handling country related data </param>
        public CountriesController(ICountryRepository countryRepository, ICountryService countryService)
        {
            _countryRepository = countryRepository;
            _countryService = countryService;
        }
        
        // GET: api/countries 
        [OutputCache(PolicyName = OutputCachePolicies.PublicCatalogue)]
        [HttpGet]
        public Dictionary<string,int> Get()
        {
            return _countryRepository.getGenreCounts();
        }
        
        // GET: api/countries/all
        [OutputCache(PolicyName = OutputCachePolicies.PublicCatalogue)]
        [HttpGet("all")]
        public ICollection<Country> GetCountries()
        {
            return _countryRepository.getAllCountries();
        }
        
        // GET: api/countries/groupings
        // Continent/region taxonomy with genre counts, used by the browse pages
        // to offer navigation between sibling regions and up to the continent.
        // Declared before {key} so "groupings" is not captured as a country key.
        [OutputCache(PolicyName = OutputCachePolicies.PublicCatalogue)]
        [HttpGet("groupings")]
        public ICollection<GroupingDTO> GetGroupings()
        {
            return _countryRepository.getGroupings();
        }

        // GET: api/countries/{id}/genres
        [HttpGet("{id}/genres")]
        public ICollection<Genre> Get(Guid id)
        {
            return _countryRepository.getGenres(id);
        }
        
        // GET: api/countries/{key}
        [OutputCache(PolicyName = OutputCachePolicies.PublicCatalogue)]
        [HttpGet("{key}")]
        public CountryDTO Getter(string key)
        {
            return _countryService.getCountry(key);
        }

        // POST api/<ViewController>
        [HttpPost]
        public void Post([FromBody] string value)
        {
        }

        // PUT api/<ViewController>/5
        [HttpPut("{id}")]
        public void Put(int id, [FromBody] string value)
        {
        }

        // DELETE api/<ViewController>/5
        [HttpDelete("{id}")]
        public void Delete(int id)
        {
        }
    }
}
