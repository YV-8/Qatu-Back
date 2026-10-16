using Microsoft.EntityFrameworkCore;
namespace qatu_Backend.DataAccess.Repositories;

public class ApplicationDbContext : DbContext
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    /* Para la creacion de entidades es por ejemplo:
       public DbSet<NombreEntidad> NombreEntidad { get; set; }
    */
}
