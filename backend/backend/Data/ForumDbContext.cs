using Microsoft.EntityFrameworkCore;

namespace backend.Data;

public class ForumDbContext : DbContext
{
    public ForumDbContext(DbContextOptions options) : base(options)
    {
    }

}
