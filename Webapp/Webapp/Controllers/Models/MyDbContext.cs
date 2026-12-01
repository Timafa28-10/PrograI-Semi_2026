using Microsoft.EntityFrameworkCore;
namespace Webapp.Controllers.Models
{
    public class MyDbContext : DbContext
    {
        public DbSet<webapp.Models.Docente> Docente { get; set; } = default!;
        public DbSet<webapp.Models.Materia> Materia { get; set; } = default!;
        public MyDbContext() { }
        public MyDbContext(DbContextOptions<MyDbContext> options) : base(options) { }
        public DbSet<Alumno> Alumnos { get; set; }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);
            modelBuilder.Entity<Alumno>().HasKey(a => a.IdAlumno);
        }

    }

}

