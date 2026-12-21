using ACST.Database.ApplicationDbContextModels.Models;
using ACST.Domain.Features.GoogleCalendar;
using ACST.Shared;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace ACST.Domain.Features.ClassSessions;

public sealed partial class ClassSessionService(
    AppDbContext context,
    IGoogleCalendarService googleCalendarService,
    ILogger<ClassSessionService> logger,
    IConfiguration? configuration = null,
    IHttpContextAccessor? httpContextAccessor = null) : IClassSessionService
{
    private readonly AppDbContext _context = context;
    private readonly IGoogleCalendarService _googleCalendarService = googleCalendarService;
    private readonly ILogger<ClassSessionService> _logger = logger;
    private readonly IConfiguration? _configuration = configuration;
    private readonly IHttpContextAccessor? _httpContextAccessor = httpContextAccessor;

    private CurrentUserContext? CurrentUser =>
        _httpContextAccessor?.HttpContext?.Items.TryGetValue(CurrentUserContext.ContextItemKey, out var value) == true
            ? value as CurrentUserContext
            : null;

    private int? CurrentUserId => CurrentUser?.UserId;

    private bool IsAdmin => CurrentUser?.IsAdmin ?? false;

    private bool CanAccess(TblSession session)
    {
        var user = CurrentUser;
        if (user is null || !user.IsAuthenticated)
        {
            return false;
        }

        return user.IsAdmin || session.UserId == user.UserId;
    }

    private IQueryable<TblSession> ActiveSessions
    {
        get
        {
            var query = _context.TblSessions
                .AsNoTracking()
                .Where(s => !s.IsDeleted && (s.Module == null || !s.Module.IsDeleted) && (s.Semester == null || !s.Semester.IsDeleted));

            var user = CurrentUser;
            if (user is null || !user.IsAuthenticated)
            {
                return query.Where(_ => false);
            }

            return user.IsAdmin
                ? query
                : query.Where(s => s.UserId == user.UserId);
        }
    }
}
