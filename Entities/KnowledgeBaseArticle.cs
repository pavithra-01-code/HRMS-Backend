#nullable enable
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using Microsoft.EntityFrameworkCore;

namespace Hrms.Entities;

[Table("KnowledgeBaseArticle", Schema = "hlp")]
[Index("CompanyId", "Category", "Status", Name = "IX_hlp_KnowledgeBaseArticle_Category_Status")]
[Index("PublicId", Name = "UX_hlp_KnowledgeBaseArticle_PublicId", IsUnique = true)]
public partial class KnowledgeBaseArticle
{
    [Key]
    public long Id { get; set; }

    public Guid PublicId { get; set; }

    public long CompanyId { get; set; }

    [StringLength(300)]
    public string Title { get; set; } = null!;

    [StringLength(100)]
    public string Category { get; set; } = null!;

    public string Content { get; set; } = null!;

    [StringLength(30)]
    public string Status { get; set; } = null!;

    public int ViewCount { get; set; }

    public int HelpfulCount { get; set; }

    public int NotHelpfulCount { get; set; }

    [Precision(3)]
    public DateTime? PublishedDate { get; set; }

    [Precision(3)]
    public DateTime CreatedDate { get; set; }

    public long? CreatedBy { get; set; }

    [Precision(3)]
    public DateTime? ModifiedDate { get; set; }

    public long? ModifiedBy { get; set; }

    [Precision(3)]
    public DateTime? DeletedDate { get; set; }

    public long? DeletedBy { get; set; }

    public bool IsDeleted { get; set; }

    public bool IsActive { get; set; }

    public byte[] VersionNo { get; set; } = null!;

    [ForeignKey("CompanyId")]
    [InverseProperty("KnowledgeBaseArticles")]
    public virtual Company Company { get; set; } = null!;
}
