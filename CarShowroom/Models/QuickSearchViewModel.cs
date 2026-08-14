using System.Collections.Generic;

namespace CarShowroom.Models
{
    /// <summary>Combined results for the dashboard search box.</summary>
    public class QuickSearchViewModel
    {
        public string Query { get; set; } = string.Empty;

        public bool HasSearched => !string.IsNullOrWhiteSpace(Query);

        public List<Car> Cars { get; set; } = new();

        public List<Customer> Customers { get; set; } = new();

        public List<Document> Documents { get; set; } = new();

        public List<Note> Notes { get; set; } = new();

        public int TotalResults => Cars.Count + Customers.Count + Documents.Count + Notes.Count;
    }
}
