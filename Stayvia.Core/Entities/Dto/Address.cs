using System.ComponentModel.DataAnnotations;

namespace db1.Entities.Dto
{
    public class AddressInput
    {
        [StringLength(50, ErrorMessage = "House/unit number can be up to 50 characters.")]
        public string? HouseNumber { get; set; }

        [Required(ErrorMessage = "Street is required.")]
        [StringLength(150, ErrorMessage = "Street can be up to 150 characters.")]
        public string? Street { get; set; }

        [StringLength(100, ErrorMessage = "Barangay can be up to 100 characters.")]
        public string? Barangay { get; set; }

        [Required(ErrorMessage = "City is required.")]
        [StringLength(100, ErrorMessage = "City can be up to 100 characters.")]
        public string? City { get; set; }

        [StringLength(100, ErrorMessage = "Province can be up to 100 characters.")]
        public string? Province { get; set; }

        [StringLength(20, ErrorMessage = "Postal code can be up to 20 characters.")]
        public string? PostalCode { get; set; }

        [Required(ErrorMessage = "Country is required.")]
        [StringLength(100, ErrorMessage = "Country can be up to 100 characters.")]
        public string? Country { get; set; } = "Philippines";
    }
}

