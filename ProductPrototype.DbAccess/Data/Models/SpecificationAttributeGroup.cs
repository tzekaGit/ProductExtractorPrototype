using System.ComponentModel.DataAnnotations.Schema;

namespace ProductPrototype.DbAccess.Data.Models;

/// <summary>
/// Represents a specification attribute group
/// </summary>
/// 
[Table("SpecificationAttributeGroup")]
public partial class SpecificationAttributeGroup : BaseEntity
{
    /// <summary>
    /// Gets or sets the name
    /// </summary>
    public string Name { get; set; }

    /// <summary>
    /// Gets or sets the display order
    /// </summary>
    public int DisplayOrder { get; set; }
}