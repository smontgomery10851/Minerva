using Minerva.Core.Models;

namespace Minerva.Core.Interfaces;

public interface ITicketService
{
    /// <summary>Looks up a ticket by its ID (e.g. "ENG-15318"). Returns null if not found or not configured.</summary>
    Task<TicketSummary?> GetByIdAsync(string ticketId);
}
