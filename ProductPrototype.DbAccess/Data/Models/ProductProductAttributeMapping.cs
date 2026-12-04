using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ProductPrototype.DbAccess.Data.Models;

[Table("Product_ProductAttribute_Mapping")]
public partial class ProductProductAttributeMapping
{
    [Key]
    public int Id { get; set; }

    public int ProductAttributeId { get; set; }

    public int ProductId { get; set; }

    public string? TextPrompt { get; set; }

    public bool IsRequired { get; set; }

    public int AttributeControlTypeId { get; set; }

    public int DisplayOrder { get; set; }

    public int? ValidationMinLength { get; set; }

    public int? ValidationMaxLength { get; set; }

    public string? ValidationFileAllowedExtensions { get; set; }

    public int? ValidationFileMaximumSize { get; set; }

    public string? DefaultValue { get; set; }

    public string? ConditionAttributeXml { get; set; }
}
