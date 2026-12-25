using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace SAFinal.Server.Models;

public class SAFinalContext(DbContextOptions<SAFinalContext> options) : IdentityDbContext<Student>(options)
{
    public DbSet<StudentIdDeptCode> StudentIdDeptCodes => Set<StudentIdDeptCode>();
    public DbSet<CurriculumVersion> CurriculumVersions => Set<CurriculumVersion>();
    public DbSet<CurriculumAssignment> CurriculumAssignments => Set<CurriculumAssignment>();
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<Enrollment> Enrollments => Set<Enrollment>();
    public DbSet<CreditRequirement> CreditRequirements => Set<CreditRequirement>();
    public DbSet<CreditSubRequirement> CreditSubRequirements => Set<CreditSubRequirement>();
    public DbSet<CourseCreditRule> CourseCreditRules => Set<CourseCreditRule>();
    public DbSet<RequiredCourseRequirement> RequiredCourseRequirements => Set<RequiredCourseRequirement>();
    public DbSet<CourseSubstitutionRule> CourseSubstitutionRules => Set<CourseSubstitutionRule>();
    public DbSet<GeneralEdRecord> GeneralEdRecords => Set<GeneralEdRecord>();
    public DbSet<CommonItemState> CommonItemStates => Set<CommonItemState>();
    public DbSet<MinorRule> MinorRules => Set<MinorRule>();
    public DbSet<MinorRuleItem> MinorRuleItems => Set<MinorRuleItem>();
    public DbSet<MinorRuleGroup> MinorRuleGroups => Set<MinorRuleGroup>();
    public DbSet<MinorRuleSubstitution> MinorRuleSubstitutions => Set<MinorRuleSubstitution>();
    public DbSet<CourseSection> CourseSections => Set<CourseSection>();
    public DbSet<ClassMeeting> ClassMeetings => Set<ClassMeeting>();

    protected override void ConfigureConventions(ModelConfigurationBuilder cb)
    {
        // 學分與數值一律 decimal，可到 0.5（QR-03）；列舉存成字串，資料庫可讀。
        cb.Properties<decimal>().HavePrecision(6, 1);
        cb.Properties<Enum>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<Student>(e =>
        {
            // 一個學號一個帳號：Identity 的 NormalizedUserName 已有唯一索引（BR-09①）。
            e.Property(x => x.Department).HasMaxLength(40);
            e.Property(x => x.Program).HasMaxLength(20);
            e.Property(x => x.StudyMode).HasMaxLength(20);
            e.Property(x => x.Track).HasMaxLength(30);
            e.Property(x => x.Name).HasMaxLength(40);
            e.Property(x => x.DeptCode).HasMaxLength(3);
            e.Property(x => x.DoubleMajorDepartment).HasMaxLength(40);
            e.Property(x => x.MinorDepartment).HasMaxLength(40);
            e.HasOne(x => x.DeptCodeRef).WithMany().HasForeignKey(x => x.DeptCode).OnDelete(DeleteBehavior.Restrict);
            // 組合關係：刪除帳號時串聯刪除本人的修課與門檻紀錄（FR-11、BR-09④）。
            e.HasMany(x => x.Enrollments).WithOne(x => x.Student).HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.GeneralEdRecords).WithOne(x => x.Student).HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.CommonItemStates).WithOne(x => x.Student).HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<StudentIdDeptCode>(e =>
        {
            e.HasKey(x => x.Code);
            e.Property(x => x.Code).HasMaxLength(3);
            e.Property(x => x.Department).HasMaxLength(40);
            e.Property(x => x.College).HasMaxLength(20);
        });

        b.Entity<CurriculumVersion>(e =>
        {
            e.Property(x => x.Department).HasMaxLength(40);
            e.Property(x => x.College).HasMaxLength(20);
            e.Property(x => x.Program).HasMaxLength(20);
            e.Property(x => x.StudyMode).HasMaxLength(20);
            e.Property(x => x.Track).HasMaxLength(30);
            e.Property(x => x.VersionLabel).HasMaxLength(40);
            e.Property(x => x.FileHash).HasMaxLength(64);
            e.Property(x => x.RulesContentHash).HasMaxLength(64);
            e.HasIndex(x => new { x.Department, x.Program, x.DocumentYear });
        });

        b.Entity<CurriculumAssignment>(e =>
        {
            e.Property(x => x.Department).HasMaxLength(40);
            e.Property(x => x.Program).HasMaxLength(20);
            e.Property(x => x.StudyMode).HasMaxLength(20);
            // 同一個「系所＋學制＋修讀方式＋入學年度」只指向一份現行版本（BR-05①）。
            e.HasIndex(x => new { x.Department, x.Program, x.StudyMode, x.AdmissionYear }).IsUnique();
            e.HasOne(x => x.CurriculumVersion).WithMany().HasForeignKey(x => x.CurriculumVersionId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<Course>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(20);
            e.Property(x => x.Name).HasMaxLength(80);
            e.Property(x => x.NameEn).HasMaxLength(200);
            e.Property(x => x.OfferingUnit).HasMaxLength(40);
            // 開課單位＋課名＋學分＋來源唯一（BR-03）。HasFilter(null)：不要 EF 預設的 IS NOT NULL 篩選，
            // 自填課程（OfferingUnit 為 null）才會依（課名, 學分）唯一，同時建立時靠這個索引收斂。
            e.HasIndex(x => new { x.OfferingUnit, x.Name, x.Credits, x.Origin }).IsUnique().HasFilter(null);
        });

        b.Entity<Enrollment>(e =>
        {
            e.Property(x => x.Term).HasMaxLength(8);
            e.Property(x => x.Source).HasMaxLength(20);
            e.HasIndex(x => new { x.StudentId, x.CourseId, x.Term }).IsUnique();
            e.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.TransferCourse).WithMany().HasForeignKey(x => x.TransferCourseId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<CreditRequirement>(e =>
        {
            e.Property(x => x.Category).HasMaxLength(30);
            e.Property(x => x.Name).HasMaxLength(40);
            e.Property(x => x.ApplicableTrack).HasMaxLength(30);
            e.HasIndex(x => new { x.CurriculumVersionId, x.Category, x.ApplicableTrack }).IsUnique();
            e.HasOne(x => x.CurriculumVersion).WithMany(v => v.CreditRequirements).HasForeignKey(x => x.CurriculumVersionId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<CourseCreditRule>(e =>
        {
            e.Property(x => x.Domain).HasMaxLength(40);
            e.Property(x => x.ListedTerm).HasMaxLength(10);
            e.HasIndex(x => new { x.CreditRequirementId, x.CourseId }).IsUnique();
            e.HasOne(x => x.CreditRequirement).WithMany(r => r.CourseRules).HasForeignKey(x => x.CreditRequirementId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<CreditSubRequirement>(e =>
        {
            e.Property(x => x.Name).HasMaxLength(60);
            // Domains：EF Core 8 基本型別集合（SQL Server 存成 JSON 字串）；Caps：擁有型別，同樣以 JSON 欄位存放
            e.OwnsMany(x => x.Caps, cb => { cb.ToJson(); cb.Property(c => c.Domain).HasMaxLength(40); });
            e.HasIndex(x => new { x.CreditRequirementId, x.Name }).IsUnique();
            e.HasOne(x => x.CreditRequirement).WithMany(r => r.SubRequirements).HasForeignKey(x => x.CreditRequirementId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<RequiredCourseRequirement>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(10);
            e.Property(x => x.Category).HasMaxLength(30);
            e.Property(x => x.ListedTerm).HasMaxLength(10);
            e.Property(x => x.ApplicableTrack).HasMaxLength(30);
            e.HasIndex(x => new { x.CurriculumVersionId, x.Code }).IsUnique();
            e.HasOne(x => x.CurriculumVersion).WithMany(v => v.RequiredCourses).HasForeignKey(x => x.CurriculumVersionId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<CourseSubstitutionRule>(e =>
        {
            e.HasOne(x => x.RequiredCourseRequirement).WithMany(r => r.Substitutions).HasForeignKey(x => x.RequiredCourseRequirementId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.SubstituteCourse).WithMany().HasForeignKey(x => x.SubstituteCourseId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<MinorRule>(e =>
        {
            e.Property(x => x.Department).HasMaxLength(40);
            e.Property(x => x.PendingReason).HasMaxLength(300);
            e.Property(x => x.ContentHash).HasMaxLength(64);
            // 一個（加修學系, 申請學年度）只有一份規則
            e.HasIndex(x => new { x.Department, x.ApplicationYear }).IsUnique();
            e.HasMany(x => x.Items).WithOne(x => x.MinorRule).HasForeignKey(x => x.MinorRuleId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Groups).WithOne(x => x.MinorRule).HasForeignKey(x => x.MinorRuleId).OnDelete(DeleteBehavior.Cascade);
            e.HasMany(x => x.Substitutions).WithOne(x => x.MinorRule).HasForeignKey(x => x.MinorRuleId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<MinorRuleItem>(e =>
        {
            e.Property(x => x.Code).HasMaxLength(10);
            e.HasOne(x => x.Course).WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.Group).WithMany(g => g.Items).HasForeignKey(x => x.GroupId).OnDelete(DeleteBehavior.NoAction);
        });

        b.Entity<MinorRuleGroup>(e => e.Property(x => x.Name).HasMaxLength(60));

        b.Entity<MinorRuleSubstitution>(e =>
        {
            e.Property(x => x.Basis).HasMaxLength(60);
            e.HasOne(x => x.RequiredItem).WithMany().HasForeignKey(x => x.RequiredItemId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne(x => x.SubstituteCourse).WithMany().HasForeignKey(x => x.SubstituteCourseId).OnDelete(DeleteBehavior.Restrict);
        });

        b.Entity<GeneralEdRecord>(e =>
        {
            e.Property(x => x.Group).HasMaxLength(10);
            e.Property(x => x.Domain).HasMaxLength(20);
            e.Property(x => x.CatalogKey).HasMaxLength(120);
            e.Property(x => x.Name).HasMaxLength(80);
            // 同學生同課名只能登錄一次
            e.HasIndex(x => new { x.StudentId, x.Name }).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_GeneralEdRecord_Credits_Positive", "[Credits] > 0"));
        });

        b.Entity<CommonItemState>(e =>
        {
            e.HasKey(x => new { x.StudentId, x.Key });
            e.Property(x => x.Key).HasMaxLength(30);
            e.ToTable(t => t.HasCheckConstraint("CK_CommonItemState_Value_NonNegative", "[Value] IS NULL OR [Value] >= 0"));
        });

        b.Entity<CourseSection>(e =>
        {
            e.Property(x => x.Id).HasMaxLength(20);
            e.Property(x => x.Term).HasMaxLength(8);
            e.Property(x => x.CourseCode).HasMaxLength(20);
            e.HasIndex(x => new { x.Term, x.CourseCode });
        });

        b.Entity<ClassMeeting>(e =>
        {
            e.Property(x => x.CourseSectionId).HasMaxLength(20);
            e.Property(x => x.StartTime).HasMaxLength(5);
            e.Property(x => x.EndTime).HasMaxLength(5);
            e.HasOne(x => x.CourseSection).WithMany(s => s.Meetings).HasForeignKey(x => x.CourseSectionId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
