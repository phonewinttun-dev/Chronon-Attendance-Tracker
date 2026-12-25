using ACST.Database.ApplicationDbContextModels.Models;
using Microsoft.EntityFrameworkCore;

namespace ACST.Domain.Features.Modules;

internal static class ModuleQueryExtensions
{
    /// <summary>
    /// Keeps modules whose name, code or teacher contains the term, ignoring case. A blank term keeps every module.
    /// </summary>
    public static IQueryable<TblModule> WhereMatchesTerm(this IQueryable<TblModule> query, string? searchTerm, bool isNpgsql)
    {
        if (string.IsNullOrWhiteSpace(searchTerm))
        {
            return query;
        }

        var term = searchTerm.Trim();
        if (isNpgsql)
        {
            var pattern = $"%{term}%";
            return query.Where(m =>
                EF.Functions.ILike(m.Name, pattern) ||
                EF.Functions.ILike(m.ModuleCode, pattern) ||
                (m.TeacherName != null && EF.Functions.ILike(m.TeacherName, pattern)));
        }

        return query.Where(m =>
            m.Name.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            m.ModuleCode.Contains(term, StringComparison.OrdinalIgnoreCase) ||
            (m.TeacherName != null && m.TeacherName.Contains(term, StringComparison.OrdinalIgnoreCase)));
    }
}
