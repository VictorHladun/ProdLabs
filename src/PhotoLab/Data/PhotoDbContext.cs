using Microsoft.EntityFrameworkCore;
using PhotoLab.Models;

namespace PhotoLab.Data;

public class PhotoDbContext(DbContextOptions<PhotoDbContext> options) : DbContext(options)
{
    public DbSet<Photo> Photos => Set<Photo>();
    public DbSet<PhotoTag> Tags => Set<PhotoTag>();
}
