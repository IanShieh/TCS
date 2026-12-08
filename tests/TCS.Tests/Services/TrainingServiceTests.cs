using FluentAssertions;
using Moq;
using TCS.Core.DTOs;
using TCS.Core.DTOs.Requests;
using TCS.Core.Entities;
using TCS.Core.Interfaces;
using TCS.Core.Services;
using Xunit;

namespace TCS.Tests.Services;

public class TrainingServiceTests
{
    private static TrainingService BuildSvc(
        ITrainingRepository? trainingRepo = null,
        ILicenseRepository? licenseRepo = null,
        IEmployeeRepository? empRepo = null) =>
        new(trainingRepo ?? Mock.Of<ITrainingRepository>(),
            licenseRepo ?? Mock.Of<ILicenseRepository>(),
            empRepo ?? Mock.Of<IEmployeeRepository>());

    // ── CreateHeader ───────────────────────────────────────────────────────

    [Fact]
    public async Task CreateHeader_Hours_FromLicense()
    {
        var licenseRepo = new Mock<ILicenseRepository>();
        licenseRepo.Setup(r => r.GetByIdAsync("1.1", default))
            .ReturnsAsync(new LicenseMaster { LicenseType = "1.1", Description = "Test", Hours = 24, Years = 2 });

        var trainingRepo = new Mock<ITrainingRepository>();
        trainingRepo.Setup(r => r.HeaderExistsAsync("E001", "1.1", default)).ReturnsAsync(false);
        trainingRepo.Setup(r => r.AddHeaderAsync(It.IsAny<TrainingHeader>(), default)).Returns(Task.CompletedTask);

        var result = await BuildSvc(trainingRepo.Object, licenseRepo.Object).CreateHeaderAsync(
            new CreateTrainingHeaderRequest("E001", "1.1", null, null));
        Assert.Equal(24, result.Hours);
        Assert.Equal(2, result.Years);
    }

    [Fact]
    public async Task CreateHeader_AlreadyExists_ThrowsInvalidOperation()
    {
        var trainingRepo = new Mock<ITrainingRepository>();
        trainingRepo.Setup(r => r.HeaderExistsAsync("E001", "1.1", default)).ReturnsAsync(true);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            BuildSvc(trainingRepo.Object).CreateHeaderAsync(new CreateTrainingHeaderRequest("E001", "1.1", null, null)));
    }

    [Fact]
    public async Task CreateHeader_LicenseNotFound_ThrowsKeyNotFound()
    {
        var trainingRepo = new Mock<ITrainingRepository>();
        trainingRepo.Setup(r => r.HeaderExistsAsync("E001", "9.9", default)).ReturnsAsync(false);

        var licenseRepo = new Mock<ILicenseRepository>();
        licenseRepo.Setup(r => r.GetByIdAsync("9.9", default)).ReturnsAsync((LicenseMaster?)null);

        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            BuildSvc(trainingRepo.Object, licenseRepo.Object).CreateHeaderAsync(
                new CreateTrainingHeaderRequest("E001", "9.9", null, null)));
    }

    [Fact]
    public async Task CreateHeader_StandaloneCategory_NoChildren_Succeeds()
    {
        // 無小類大類（HasChildLicensesAsync 回 false）、IsOther=false → 成功，Hours/Years 帶主檔
        var licenseRepo = new Mock<ILicenseRepository>();
        licenseRepo.Setup(r => r.GetByIdAsync("5", default))
            .ReturnsAsync(new LicenseMaster { LicenseType = "5", Description = "獨立真證照", Hours = 8, Years = 1 });
        licenseRepo.Setup(r => r.HasChildLicensesAsync("5", default)).ReturnsAsync(false);

        var trainingRepo = new Mock<ITrainingRepository>();
        trainingRepo.Setup(r => r.HeaderExistsAsync("E001", "5", default)).ReturnsAsync(false);
        TrainingHeader? added = null;
        trainingRepo.Setup(r => r.AddHeaderAsync(It.IsAny<TrainingHeader>(), default))
            .Callback<TrainingHeader, CancellationToken>((h, _) => added = h)
            .Returns(Task.CompletedTask);

        var result = await BuildSvc(trainingRepo.Object, licenseRepo.Object).CreateHeaderAsync(
            new CreateTrainingHeaderRequest("E001", "5", null, null));

        result.LicenseType.Should().Be("5");
        result.Hours.Should().Be(8);
        result.Years.Should().Be(1);
        added!.LicenseType.Should().Be("5");
    }

    [Fact]
    public async Task CreateHeader_CategoryWithChildren_ThrowsInvalidOperation()
    {
        // 有小類大類（HasChildLicensesAsync 回 true）→ 丟 InvalidOperationException（含「小類」）
        var licenseRepo = new Mock<ILicenseRepository>();
        licenseRepo.Setup(r => r.GetByIdAsync("1", default))
            .ReturnsAsync(new LicenseMaster { LicenseType = "1", Description = "電氣大類" });
        licenseRepo.Setup(r => r.HasChildLicensesAsync("1", default)).ReturnsAsync(true);

        var trainingRepo = new Mock<ITrainingRepository>();
        trainingRepo.Setup(r => r.HeaderExistsAsync("E001", "1", default)).ReturnsAsync(false);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            BuildSvc(trainingRepo.Object, licenseRepo.Object).CreateHeaderAsync(
                new CreateTrainingHeaderRequest("E001", "1", null, null)));
        ex.Message.Should().Contain("小類");
    }

    [Fact]
    public async Task CreateHeader_ReservedCode99_NonOther_ThrowsInvalidOperation()
    {
        // LicenseType="99"、IsOther=false → 丟 InvalidOperationException（含「其他」）
        var licenseRepo = new Mock<ILicenseRepository>();
        licenseRepo.Setup(r => r.GetByIdAsync("99", default))
            .ReturnsAsync(new LicenseMaster { LicenseType = "99", Description = "其他" });

        var trainingRepo = new Mock<ITrainingRepository>();
        trainingRepo.Setup(r => r.HeaderExistsAsync("E001", "99", default)).ReturnsAsync(false);

        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            BuildSvc(trainingRepo.Object, licenseRepo.Object).CreateHeaderAsync(
                new CreateTrainingHeaderRequest("E001", "99", null, null)));
        ex.Message.Should().Contain("其他");
    }

    [Fact]
    public async Task CreateHeader_Other_Major_GeneratesNextSequence()
    {
        var licenseRepo = new Mock<ILicenseRepository>();
        licenseRepo.Setup(r => r.GetByIdAsync("99", default))
            .ReturnsAsync(new LicenseMaster { LicenseType = "99", Description = "其他", Hours = null, Years = null });

        var trainingRepo = new Mock<ITrainingRepository>();
        trainingRepo.Setup(r => r.GetHeaderLicenseTypesByPrefixAsync("E001", "99", default))
            .ReturnsAsync(new List<string> { "99.1", "99.2" });
        trainingRepo.Setup(r => r.HeaderExistsAsync("E001", "99.3", default)).ReturnsAsync(false);
        TrainingHeader? added = null;
        trainingRepo.Setup(r => r.AddHeaderAsync(It.IsAny<TrainingHeader>(), default))
            .Callback<TrainingHeader, CancellationToken>((h, _) => added = h)
            .Returns(Task.CompletedTask);

        var req = new CreateTrainingHeaderRequest("E001", "99", "我的自定義證照", null, IsOther: true, Hours: 10, Years: 3);
        var result = await BuildSvc(trainingRepo.Object, licenseRepo.Object).CreateHeaderAsync(req);

        result.LicenseType.Should().Be("99.3");
        result.Hours.Should().Be(10);
        result.Years.Should().Be(3);
        result.Remark.Should().Be("我的自定義證照");
        added!.LicenseType.Should().Be("99.3");
    }

    [Fact]
    public async Task CreateHeader_Other_Minor_GeneratesTwoDotCode_DefaultsNullHours()
    {
        var licenseRepo = new Mock<ILicenseRepository>();
        licenseRepo.Setup(r => r.GetByIdAsync("1", default))
            .ReturnsAsync(new LicenseMaster { LicenseType = "1", Description = "電氣", Hours = null, Years = null });

        var trainingRepo = new Mock<ITrainingRepository>();
        trainingRepo.Setup(r => r.GetHeaderLicenseTypesByPrefixAsync("E001", "1.0", default))
            .ReturnsAsync(new List<string>());
        trainingRepo.Setup(r => r.HeaderExistsAsync("E001", "1.0.1", default)).ReturnsAsync(false);
        trainingRepo.Setup(r => r.AddHeaderAsync(It.IsAny<TrainingHeader>(), default)).Returns(Task.CompletedTask);

        var req = new CreateTrainingHeaderRequest("E001", "1", "現場自訂", null, IsOther: true);
        var result = await BuildSvc(trainingRepo.Object, licenseRepo.Object).CreateHeaderAsync(req);

        result.LicenseType.Should().Be("1.0.1");
        result.Hours.Should().BeNull();
        result.Years.Should().BeNull();
    }

    // ── GetHeader ──────────────────────────────────────────────────────────

    [Fact]
    public async Task GetHeader_NotFound_ThrowsKeyNotFound()
    {
        var trainingRepo = new Mock<ITrainingRepository>();
        trainingRepo.Setup(r => r.GetHeaderAsync("E001", "9.9", true, default)).ReturnsAsync((TrainingHeader?)null);
        await Assert.ThrowsAsync<KeyNotFoundException>(() =>
            BuildSvc(trainingRepo.Object).GetHeaderAsync("E001", "9.9"));
    }

    // ── UpdateHeader ───────────────────────────────────────────────────────

    [Fact]
    public async Task UpdateHeader_UpdatesRemark()
    {
        var header = new TrainingHeader
        {
            EmployeeId = "E001", LicenseType = "1.1", Hours = 16,
            Remark = "舊備註",
            Details = new List<TrainingDetail>()
        };
        var trainingRepo = new Mock<ITrainingRepository>();
        trainingRepo.Setup(r => r.GetHeaderAsync("E001", "1.1", true, default)).ReturnsAsync(header);
        trainingRepo.Setup(r => r.UpdateHeaderAsync(It.IsAny<TrainingHeader>(), default)).Returns(Task.CompletedTask);

        var dto = await BuildSvc(trainingRepo.Object).UpdateHeaderAsync(
            new UpdateTrainingHeaderRequest("E001", "1.1", "新備註", null));
        dto.Remark.Should().Be("新備註");
    }

    // ── AddDetail ──────────────────────────────────────────────────────────

    [Fact]
    public async Task AddDetail_FirstRecord_MustBeType1()
    {
        var header = new TrainingHeader
        {
            EmployeeId = "E001", LicenseType = "1.1", Hours = 16,
            Details = new List<TrainingDetail>()
        };
        var repoMock = new Mock<ITrainingRepository>();
        repoMock.Setup(r => r.GetHeaderAsync("E001", "1.1", true, default)).ReturnsAsync(header);

        var req = new CreateTrainingDetailRequest("E001", "1.1", DateOnly.FromDateTime(DateTime.Today.AddMonths(-1)), 2, 8m);
        await Assert.ThrowsAsync<InvalidOperationException>(() => BuildSvc(repoMock.Object).AddDetailAsync(req));
    }

    [Fact]
    public async Task AddDetail_SecondRecordType1_Reacquire_Succeeds()
    {
        var existing = DateTime.Today.AddMonths(-3);
        var header = new TrainingHeader
        {
            EmployeeId = "E001", LicenseType = "1.1", Hours = 16,
            Details = new List<TrainingDetail>
            {
                new() { EmployeeId = "E001", LicenseType = "1.1", TrainingDate = existing, TrainingType = 1, Hours = 0m }
            }
        };
        var repoMock = new Mock<ITrainingRepository>();
        repoMock.Setup(r => r.GetHeaderAsync("E001", "1.1", true, default)).ReturnsAsync(header);
        repoMock.Setup(r => r.AddDetailAsync(It.IsAny<TrainingDetail>(), default)).Returns(Task.CompletedTask);

        // 過期重考：已有紀錄仍可新增「取得證照」（2026-08-07 T4）
        var req = new CreateTrainingDetailRequest("E001", "1.1", DateOnly.FromDateTime(existing.AddMonths(1)), 1, null);
        var dto = await BuildSvc(repoMock.Object).AddDetailAsync(req);
        dto.TrainingType.Should().Be(1);
    }

    [Fact]
    public async Task AddDetail_DuplicateDate_ThrowsInvalidOperation()
    {
        var existingDate = DateTime.Today.AddMonths(-2);
        var header = new TrainingHeader
        {
            EmployeeId = "E001", LicenseType = "1.1", Hours = 16,
            Details = new List<TrainingDetail>
            {
                new() { EmployeeId = "E001", LicenseType = "1.1", TrainingDate = existingDate, TrainingType = 1, Hours = 4m }
            }
        };
        var repoMock = new Mock<ITrainingRepository>();
        repoMock.Setup(r => r.GetHeaderAsync("E001", "1.1", true, default)).ReturnsAsync(header);

        var req = new CreateTrainingDetailRequest("E001", "1.1", DateOnly.FromDateTime(existingDate), 2, 4m);
        await Assert.ThrowsAsync<InvalidOperationException>(() => BuildSvc(repoMock.Object).AddDetailAsync(req));
    }

    [Fact]
    public async Task AddDetail_ValidFirstRecord_ReturnsDto()
    {
        var header = new TrainingHeader
        {
            EmployeeId = "E001", LicenseType = "1.1", Hours = 16,
            Details = new List<TrainingDetail>()
        };
        var repoMock = new Mock<ITrainingRepository>();
        repoMock.Setup(r => r.GetHeaderAsync("E001", "1.1", true, default)).ReturnsAsync(header);
        repoMock.Setup(r => r.AddDetailAsync(It.IsAny<TrainingDetail>(), default)).Returns(Task.CompletedTask);

        var today = DateOnly.FromDateTime(DateTime.Today.AddMonths(-1));
        var req = new CreateTrainingDetailRequest("E001", "1.1", today, 1, 8m);
        var dto = await BuildSvc(repoMock.Object).AddDetailAsync(req);
        dto.TrainingType.Should().Be(1);
        dto.Hours.Should().Be(8m);
        dto.TrainingDate.Should().Be(today);
    }

    [Fact]
    public async Task AddDetail_RetrainBeforeAcquireDate_ThrowsInvalidOperation()
    {
        var acquireDate = DateTime.Today.AddMonths(-2);
        var header = new TrainingHeader
        {
            EmployeeId = "E001", LicenseType = "1.1", Hours = 16,
            Details = new List<TrainingDetail>
            {
                new() { EmployeeId = "E001", LicenseType = "1.1", TrainingDate = acquireDate, TrainingType = 1, Hours = 0m }
            }
        };
        var repoMock = new Mock<ITrainingRepository>();
        repoMock.Setup(r => r.GetHeaderAsync("E001", "1.1", true, default)).ReturnsAsync(header);

        // 回訓日期早於取得證照（anchor）日期 → 應被拒絕（否則衍生推導會忽略該筆）
        var req = new CreateTrainingDetailRequest("E001", "1.1", DateOnly.FromDateTime(acquireDate.AddMonths(-1)), 2, 4m);
        await Assert.ThrowsAsync<InvalidOperationException>(() => BuildSvc(repoMock.Object).AddDetailAsync(req));
    }

    [Fact]
    public async Task AddDetail_RetrainAfterAcquireDate_Succeeds()
    {
        var acquireDate = DateTime.Today.AddMonths(-3);
        var header = new TrainingHeader
        {
            EmployeeId = "E001", LicenseType = "1.1", Hours = 16,
            Details = new List<TrainingDetail>
            {
                new() { EmployeeId = "E001", LicenseType = "1.1", TrainingDate = acquireDate, TrainingType = 1, Hours = 0m }
            }
        };
        var repoMock = new Mock<ITrainingRepository>();
        repoMock.Setup(r => r.GetHeaderAsync("E001", "1.1", true, default)).ReturnsAsync(header);
        repoMock.Setup(r => r.AddDetailAsync(It.IsAny<TrainingDetail>(), default)).Returns(Task.CompletedTask);

        var req = new CreateTrainingDetailRequest("E001", "1.1", DateOnly.FromDateTime(acquireDate.AddMonths(1)), 2, 4m);
        var dto = await BuildSvc(repoMock.Object).AddDetailAsync(req);
        dto.TrainingType.Should().Be(2);
    }

    [Fact]
    public async Task AddDetail_DateNotAfterLatest_ThrowsInvalidOperation()
    {
        var acquireDate = DateTime.Today.AddMonths(-3);
        var latestRetrain = DateTime.Today.AddMonths(-1);
        var header = new TrainingHeader
        {
            EmployeeId = "E001", LicenseType = "1.1", Hours = 16,
            Details = new List<TrainingDetail>
            {
                new() { EmployeeId = "E001", LicenseType = "1.1", TrainingDate = acquireDate, TrainingType = 1, Hours = 0m },
                new() { EmployeeId = "E001", LicenseType = "1.1", TrainingDate = latestRetrain, TrainingType = 2, Hours = 4m }
            }
        };
        var repoMock = new Mock<ITrainingRepository>();
        repoMock.Setup(r => r.GetHeaderAsync("E001", "1.1", true, default)).ReturnsAsync(header);

        // 新增日期介於兩筆之間（早於最後一筆）→ 應被拒絕（append-only）
        var req = new CreateTrainingDetailRequest("E001", "1.1", DateOnly.FromDateTime(DateTime.Today.AddMonths(-2)), 2, 4m);
        await Assert.ThrowsAsync<InvalidOperationException>(() => BuildSvc(repoMock.Object).AddDetailAsync(req));
    }

    [Fact]
    public async Task AddDetail_HeaderNotFound_ThrowsKeyNotFound()
    {
        var repoMock = new Mock<ITrainingRepository>();
        repoMock.Setup(r => r.GetHeaderAsync("E001", "9.9", true, default)).ReturnsAsync((TrainingHeader?)null);

        var req = new CreateTrainingDetailRequest("E001", "9.9", DateOnly.FromDateTime(DateTime.Today.AddMonths(-1)), 1, 8m);
        await Assert.ThrowsAsync<KeyNotFoundException>(() => BuildSvc(repoMock.Object).AddDetailAsync(req));
    }

    // ── UpdateDetail ─────────────────────────────────────────────────────────

    [Fact]
    public async Task UpdateDetail_NonFirstRecord_ChangesTrainingType()
    {
        var first = DateTime.Today.AddMonths(-4);
        var date = DateTime.Today.AddMonths(-2);
        var detail = new TrainingDetail
        {
            EmployeeId = "E001", LicenseType = "1.1", TrainingDate = date,
            TrainingType = 2, Hours = 4m
        };
        var repoMock = new Mock<ITrainingRepository>();
        repoMock.Setup(r => r.GetDetailAsync("E001", "1.1", date, default)).ReturnsAsync(detail);
        repoMock.Setup(r => r.GetDetailsAsync("E001", "1.1", default)).ReturnsAsync(new List<TrainingDetail>
        {
            new() { EmployeeId = "E001", LicenseType = "1.1", TrainingDate = first, TrainingType = 1, Hours = 0m },
            detail
        });
        repoMock.Setup(r => r.UpdateDetailAsync(It.IsAny<TrainingDetail>(), default)).Returns(Task.CompletedTask);

        // 非首筆：類型 2 → 1（過期重考補登）
        var req = new UpdateTrainingDetailRequest("E001", "1.1", DateOnly.FromDateTime(date), 1, 6m);
        var dto = await BuildSvc(repoMock.Object).UpdateDetailAsync(req);

        dto.TrainingType.Should().Be(1);
        dto.Hours.Should().Be(6m);
    }

    [Fact]
    public async Task UpdateDetail_FirstRecord_TypeChangeThrows()
    {
        var date = DateTime.Today.AddMonths(-2);
        var detail = new TrainingDetail
        {
            EmployeeId = "E001", LicenseType = "1.1", TrainingDate = date,
            TrainingType = 1, Hours = 0m
        };
        var repoMock = new Mock<ITrainingRepository>();
        repoMock.Setup(r => r.GetDetailAsync("E001", "1.1", date, default)).ReturnsAsync(detail);
        repoMock.Setup(r => r.GetDetailsAsync("E001", "1.1", default)).ReturnsAsync(new List<TrainingDetail> { detail });

        // 首筆改回訓 → 拒絕（首筆不變式）
        var req = new UpdateTrainingDetailRequest("E001", "1.1", DateOnly.FromDateTime(date), 2, 6m);
        await Assert.ThrowsAsync<InvalidOperationException>(() => BuildSvc(repoMock.Object).UpdateDetailAsync(req));
    }

    [Fact]
    public async Task UpdateDetail_FirstRecord_KeepType1_UpdatesHours()
    {
        var date = DateTime.Today.AddMonths(-2);
        var detail = new TrainingDetail
        {
            EmployeeId = "E001", LicenseType = "1.1", TrainingDate = date,
            TrainingType = 1, Hours = 0m
        };
        var repoMock = new Mock<ITrainingRepository>();
        repoMock.Setup(r => r.GetDetailAsync("E001", "1.1", date, default)).ReturnsAsync(detail);
        repoMock.Setup(r => r.GetDetailsAsync("E001", "1.1", default)).ReturnsAsync(new List<TrainingDetail> { detail });
        repoMock.Setup(r => r.UpdateDetailAsync(It.IsAny<TrainingDetail>(), default)).Returns(Task.CompletedTask);

        var req = new UpdateTrainingDetailRequest("E001", "1.1", DateOnly.FromDateTime(date), 1, 2m);
        var dto = await BuildSvc(repoMock.Object).UpdateDetailAsync(req);
        dto.Hours.Should().Be(2m);
    }

    [Fact]
    public async Task UpdateDetail_LegacyFirstRecordType2_KeepType2_UpdatesHours()
    {
        var date = DateTime.Today.AddMonths(-2);
        var detail = new TrainingDetail
        {
            EmployeeId = "E001", LicenseType = "1.1", TrainingDate = date,
            TrainingType = 2, Hours = 4m
        };
        var repoMock = new Mock<ITrainingRepository>();
        repoMock.Setup(r => r.GetDetailAsync("E001", "1.1", date, default)).ReturnsAsync(detail);
        repoMock.Setup(r => r.GetDetailsAsync("E001", "1.1", default)).ReturnsAsync(new List<TrainingDetail> { detail });
        repoMock.Setup(r => r.UpdateDetailAsync(It.IsAny<TrainingDetail>(), default)).Returns(Task.CompletedTask);

        // legacy 首筆為回訓（違反不變式的歷史資料）：類型不變、只改時數 → 應放行
        var req = new UpdateTrainingDetailRequest("E001", "1.1", DateOnly.FromDateTime(date), 2, 6m);
        var dto = await BuildSvc(repoMock.Object).UpdateDetailAsync(req);

        dto.TrainingType.Should().Be(2);
        dto.Hours.Should().Be(6m);
    }

    [Fact]
    public async Task UpdateDetail_LegacyFirstRecordType2_UpgradeToType1_Succeeds()
    {
        var date = DateTime.Today.AddMonths(-2);
        var detail = new TrainingDetail
        {
            EmployeeId = "E001", LicenseType = "1.1", TrainingDate = date,
            TrainingType = 2, Hours = 4m
        };
        var repoMock = new Mock<ITrainingRepository>();
        repoMock.Setup(r => r.GetDetailAsync("E001", "1.1", date, default)).ReturnsAsync(detail);
        repoMock.Setup(r => r.GetDetailsAsync("E001", "1.1", default)).ReturnsAsync(new List<TrainingDetail> { detail });
        repoMock.Setup(r => r.UpdateDetailAsync(It.IsAny<TrainingDetail>(), default)).Returns(Task.CompletedTask);

        // legacy 首筆為回訓：修復為取得證照 → 應放行
        var req = new UpdateTrainingDetailRequest("E001", "1.1", DateOnly.FromDateTime(date), 1, 6m);
        var dto = await BuildSvc(repoMock.Object).UpdateDetailAsync(req);

        dto.TrainingType.Should().Be(1);
    }

    // ── GetHeaders：排序 / 進階搜尋 ──────────────────────────────────────────

    private static TrainingHeader H(string employeeId, string licenseType, string? plant = null) =>
        new() { EmployeeId = employeeId, LicenseType = licenseType, Hours = 8, Plant = plant };

    private static Mock<ITrainingRepository> HeadersRepo(params TrainingHeader[] headers)
    {
        var repo = new Mock<ITrainingRepository>();
        repo.Setup(r => r.GetHeadersAsync(It.IsAny<string?>(), It.IsAny<string?>(), default))
            .ReturnsAsync(headers.ToList());
        repo.Setup(r => r.GetDetailsAsync(It.IsAny<string>(), It.IsAny<string>(), default))
            .ReturnsAsync(new List<TrainingDetail>());
        return repo;
    }

    [Fact]
    public async Task GetHeaders_DefaultSort_LicenseTypeThenEmployeeId()
    {
        // 未指定排序 → 預設證照升冪，同證照以員編為次要排序
        var repo = HeadersRepo(H("E002", "2.2"), H("E002", "1.1"), H("E001", "1.1"));

        var result = await BuildSvc(repo.Object).GetHeadersAsync(null, null, 1, 10);
        result.Items.Select(i => (i.LicenseType, i.EmployeeId))
            .Should().Equal(("1.1", "E001"), ("1.1", "E002"), ("2.2", "E002"));
    }

    [Fact]
    public async Task GetHeaders_DefaultSort_LicenseTypeIsNaturalOrder()
    {
        // 證照排序須為數值自然排序（與證照管理頁 NaturalSortKey 一致），非字串排序
        // 字串排序會錯排成 1.1, 11.2, 16.3, 20.1, 3.2
        var repo = HeadersRepo(
            H("E001", "20.1"), H("E001", "3.2"), H("E001", "11.2"), H("E001", "1.1"), H("E001", "16.3"));

        var result = await BuildSvc(repo.Object).GetHeadersAsync(null, null, 1, 10);
        result.Items.Select(i => i.LicenseType)
            .Should().Equal("1.1", "3.2", "11.2", "16.3", "20.1");
    }

    [Fact]
    public async Task GetHeaders_SortByLicenseType_Descending_NaturalOrder()
    {
        var repo = HeadersRepo(H("E001", "3.2"), H("E001", "11.2"), H("E001", "1.1"));
        var query = new TrainingSearchQuery { SortBy = "LicenseType", SortDesc = true };

        var result = await BuildSvc(repo.Object).GetHeadersAsync(null, null, 1, 10, query);
        result.Items.Select(i => i.LicenseType).Should().Equal("11.2", "3.2", "1.1");
    }

    [Fact]
    public async Task GetHeaders_SortByEmployeeId_SecondaryLicenseTypeIsNaturalOrder()
    {
        var repo = HeadersRepo(H("E001", "11.2"), H("E001", "3.2"), H("E001", "1.1"));
        var query = new TrainingSearchQuery { SortBy = "EmployeeId" };

        var result = await BuildSvc(repo.Object).GetHeadersAsync(null, null, 1, 10, query);
        result.Items.Select(i => i.LicenseType).Should().Equal("1.1", "3.2", "11.2");
    }

    [Fact]
    public async Task GetHeaders_SortByEmployeeId_Ascending_ThenByLicenseType()
    {
        var repo = HeadersRepo(H("E002", "1.1"), H("E001", "2.2"), H("E001", "1.1"));
        var query = new TrainingSearchQuery { SortBy = "EmployeeId" };

        var result = await BuildSvc(repo.Object).GetHeadersAsync(null, null, 1, 10, query);
        result.Items.Select(i => (i.EmployeeId, i.LicenseType))
            .Should().Equal(("E001", "1.1"), ("E001", "2.2"), ("E002", "1.1"));
    }

    [Fact]
    public async Task GetHeaders_SortByEmployeeId_Descending_SecondaryStaysAscending()
    {
        var repo = HeadersRepo(H("E001", "2.2"), H("E002", "1.1"), H("E001", "1.1"));
        var query = new TrainingSearchQuery { SortBy = "EmployeeId", SortDesc = true };

        var result = await BuildSvc(repo.Object).GetHeadersAsync(null, null, 1, 10, query);
        result.Items.Select(i => (i.EmployeeId, i.LicenseType))
            .Should().Equal(("E002", "1.1"), ("E001", "1.1"), ("E001", "2.2"));
    }

    [Fact]
    public async Task GetHeaders_SortByLicenseType_Ascending_ThenByEmployeeId()
    {
        var repo = HeadersRepo(H("E002", "1.1"), H("E001", "2.2"), H("E001", "1.1"));
        var query = new TrainingSearchQuery { SortBy = "LicenseType" };

        var result = await BuildSvc(repo.Object).GetHeadersAsync(null, null, 1, 10, query);
        result.Items.Select(i => (i.LicenseType, i.EmployeeId))
            .Should().Equal(("1.1", "E001"), ("1.1", "E002"), ("2.2", "E001"));
    }

    [Fact]
    public async Task GetHeaders_SortByLicenseType_Descending_SecondaryStaysAscending()
    {
        var repo = HeadersRepo(H("E002", "1.1"), H("E001", "2.2"), H("E001", "1.1"));
        var query = new TrainingSearchQuery { SortBy = "LicenseType", SortDesc = true };

        var result = await BuildSvc(repo.Object).GetHeadersAsync(null, null, 1, 10, query);
        result.Items.Select(i => (i.LicenseType, i.EmployeeId))
            .Should().Equal(("2.2", "E001"), ("1.1", "E001"), ("1.1", "E002"));
    }

    [Fact]
    public async Task GetHeaders_Sort_AppliedBeforePagination()
    {
        // 排序須套用於全清單而非當頁：3 筆、每頁 2 筆，第 2 頁應是排序後的最後一筆
        var repo = HeadersRepo(H("E003", "1.1"), H("E001", "1.1"), H("E002", "1.1"));
        var query = new TrainingSearchQuery { SortBy = "EmployeeId" };

        var result = await BuildSvc(repo.Object).GetHeadersAsync(null, null, 2, 2, query);
        result.Items.Select(i => i.EmployeeId).Should().Equal("E003");
    }

    [Fact]
    public async Task GetHeaders_SortBy_UnknownColumn_FallsBackToDefaultSort()
    {
        var repo = HeadersRepo(H("E002", "2.2"), H("E002", "1.1"), H("E001", "1.1"));
        var query = new TrainingSearchQuery { SortBy = "Remark" };

        var result = await BuildSvc(repo.Object).GetHeadersAsync(null, null, 1, 10, query);
        result.Items.Select(i => (i.LicenseType, i.EmployeeId))
            .Should().Equal(("1.1", "E001"), ("1.1", "E002"), ("2.2", "E002"));
    }

    [Fact]
    public void TrainingSearchQuery_SortByOnly_DoesNotActivateAdvanced()
    {
        new TrainingSearchQuery { SortBy = "EmployeeId", SortDesc = true }
            .IsAdvancedActive.Should().BeFalse();
    }

    [Fact]
    public void TrainingSearchQuery_Plant_ActivatesAdvanced()
    {
        new TrainingSearchQuery { Plant = "A1" }.IsAdvancedActive.Should().BeTrue();
    }

    [Fact]
    public async Task GetHeaders_Advanced_PlantFilter_ReturnsMatchingOnly()
    {
        var repo = HeadersRepo(H("E001", "1.1", "A1"), H("E002", "1.1", "B2"), H("E003", "1.1", null));
        var query = new TrainingSearchQuery { Plant = "A1" };

        var result = await BuildSvc(repo.Object).GetHeadersAsync(null, null, 1, 10, query);
        result.Items.Select(i => i.EmployeeId).Should().Equal("E001");
    }

    [Fact]
    public async Task GetHeaders_Advanced_DepartmentFilter_IgnoresStoredWhitespace()
    {
        // DB 部門資料含尾端空白時仍應被「乾淨值」條件篩中（T4）
        var empRepo = new Mock<IEmployeeRepository>();
        empRepo.Setup(r => r.GetByIdAsync("E001", default))
            .ReturnsAsync(new Employee { EmployeeId = "E001", Name = "甲", Department = "製造部 " });
        empRepo.Setup(r => r.GetByIdAsync("E002", default))
            .ReturnsAsync(new Employee { EmployeeId = "E002", Name = "乙", Department = "品保部" });

        var repo = HeadersRepo(H("E001", "1.1"), H("E002", "1.1"));
        var query = new TrainingSearchQuery { Department = "製造部" };

        var result = await BuildSvc(repo.Object, empRepo: empRepo.Object).GetHeadersAsync(null, null, 1, 10, query);
        result.Items.Select(i => i.EmployeeId).Should().Equal("E001");
    }

    [Fact]
    public async Task GetHeaders_Advanced_DepartmentFilter_IgnoresQueryWhitespace()
    {
        // 查詢值含空白也應可比對（T4 防禦性 trim）
        var empRepo = new Mock<IEmployeeRepository>();
        empRepo.Setup(r => r.GetByIdAsync("E001", default))
            .ReturnsAsync(new Employee { EmployeeId = "E001", Name = "甲", Department = "製造部" });

        var repo = HeadersRepo(H("E001", "1.1"));
        var query = new TrainingSearchQuery { Department = " 製造部 " };

        var result = await BuildSvc(repo.Object, empRepo: empRepo.Object).GetHeadersAsync(null, null, 1, 10, query);
        result.Items.Select(i => i.EmployeeId).Should().Equal("E001");
    }

    // ── GetHeaders：離職同仁隱藏 ────────────────────────────────────────────

    [Theory]
    [InlineData("20260131", null)]   // 有離職日
    [InlineData("20260131", "")]
    [InlineData(null, "20260131")]   // MV023 有值（與員工搜尋條件一致）
    [InlineData("", "20260131")]
    public async Task GetHeaders_ExcludesResignedEmployees(string? mv022, string? mv023)
    {
        var empRepo = new Mock<IEmployeeRepository>();
        empRepo.Setup(r => r.GetByIdAsync("E001", default))
            .ReturnsAsync(new Employee { EmployeeId = "E001", Name = "在職" });
        empRepo.Setup(r => r.GetByIdAsync("E002", default))
            .ReturnsAsync(new Employee { EmployeeId = "E002", Name = "離職", MV022 = mv022, MV023 = mv023 });

        var repo = HeadersRepo(H("E001", "1.1"), H("E002", "1.1"));

        var result = await BuildSvc(repo.Object, empRepo: empRepo.Object).GetHeadersAsync(null, null, 1, 10);
        result.Items.Select(i => i.EmployeeId).Should().Equal("E001");
        result.TotalItems.Should().Be(1);
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData("        ", "        ")]   // char 欄位補空白視同空值
    public async Task GetHeaders_KeepsActiveEmployees(string? mv022, string? mv023)
    {
        var empRepo = new Mock<IEmployeeRepository>();
        empRepo.Setup(r => r.GetByIdAsync("E001", default))
            .ReturnsAsync(new Employee { EmployeeId = "E001", Name = "在職", MV022 = mv022, MV023 = mv023 });

        var repo = HeadersRepo(H("E001", "1.1"));

        var result = await BuildSvc(repo.Object, empRepo: empRepo.Object).GetHeadersAsync(null, null, 1, 10);
        result.Items.Select(i => i.EmployeeId).Should().Equal("E001");
    }

    [Fact]
    public async Task GetHeaders_KeepsHeaderWhenEmployeeNotFoundInView()
    {
        // 員工 view 查無此人時無法判定離職，保留該列避免資料無聲消失
        var repo = HeadersRepo(H("E999", "1.1"));

        var result = await BuildSvc(repo.Object).GetHeadersAsync(null, null, 1, 10);
        result.Items.Select(i => i.EmployeeId).Should().Equal("E999");
    }

    [Fact]
    public async Task GetHeaders_AdvancedMajorLicenseType_ExpandsToMinorsAndOthers()
    {
        // 大類 3 → 含本身掛單、Category=3 小類、3.x 其他證照；不含他類 4.1
        var repo = HeadersRepo(H("E001", "3"), H("E001", "3.1"), H("E001", "3.0.1"), H("E001", "4.1"));
        var licenseRepo = new Mock<ILicenseRepository>();
        licenseRepo.Setup(r => r.GetByIdAsync("3", default))
            .ReturnsAsync(new LicenseMaster { LicenseType = "3", Description = "堆高機" });
        licenseRepo.Setup(r => r.GetAllAsync(default)).ReturnsAsync(new List<LicenseMaster>
        {
            new() { LicenseType = "3", Description = "堆高機" },
            new() { LicenseType = "3.1", Description = "小類A", Category = "3" },
            new() { LicenseType = "4.1", Description = "他類小類", Category = "4" }
        });

        var query = new TrainingSearchQuery { LicenseType = "3" };
        var result = await BuildSvc(repo.Object, licenseRepo.Object).GetHeadersAsync(null, null, 1, 10, query);

        result.Items.Select(i => i.LicenseType).Should().BeEquivalentTo("3", "3.1", "3.0.1");
        // 大類不得下推 Repo 做完全比對，須改記憶體展開
        repo.Verify(r => r.GetHeadersAsync(null, null, default), Times.Once);
    }

    [Fact]
    public async Task GetHeaders_AdvancedMinorLicenseType_ExactMatchUnchanged()
    {
        var repo = HeadersRepo(H("E001", "3.1"));
        var licenseRepo = new Mock<ILicenseRepository>();
        licenseRepo.Setup(r => r.GetByIdAsync("3.1", default))
            .ReturnsAsync(new LicenseMaster { LicenseType = "3.1", Description = "小類A", Category = "3" });

        var query = new TrainingSearchQuery { LicenseType = "3.1" };
        var result = await BuildSvc(repo.Object, licenseRepo.Object).GetHeadersAsync(null, null, 1, 10, query);

        result.Items.Should().HaveCount(1);
        repo.Verify(r => r.GetHeadersAsync(null, "3.1", default), Times.Once);
    }

    [Fact]
    public async Task GetHeaders_StatusExpired_FindsExpired_ReacquiredEscapes()
    {
        // E001：2020 取證 + Years=1 → 已過期；E002：同樣過期後重考 → 脫離已過期
        var expiredHeader = new TrainingHeader { EmployeeId = "E001", LicenseType = "1.1", Hours = 8, Years = 1 };
        var reacquiredHeader = new TrainingHeader { EmployeeId = "E002", LicenseType = "1.1", Hours = 8, Years = 1 };
        var repo = new Mock<ITrainingRepository>();
        repo.Setup(r => r.GetHeadersAsync(It.IsAny<string?>(), It.IsAny<string?>(), default))
            .ReturnsAsync(new List<TrainingHeader> { expiredHeader, reacquiredHeader });
        repo.Setup(r => r.GetDetailsAsync("E001", "1.1", default)).ReturnsAsync(new List<TrainingDetail>
        {
            new() { EmployeeId = "E001", LicenseType = "1.1", TrainingDate = new DateTime(2020, 1, 1), TrainingType = 1, Hours = 0m }
        });
        repo.Setup(r => r.GetDetailsAsync("E002", "1.1", default)).ReturnsAsync(new List<TrainingDetail>
        {
            new() { EmployeeId = "E002", LicenseType = "1.1", TrainingDate = new DateTime(2020, 1, 1), TrainingType = 1, Hours = 0m },
            new() { EmployeeId = "E002", LicenseType = "1.1", TrainingDate = DateTime.Today.AddMonths(-1), TrainingType = 1, Hours = 0m }
        });

        var query = new TrainingSearchQuery { Statuses = new() { ExpiryFilter.已過期 } };
        var result = await BuildSvc(repo.Object).GetHeadersAsync(null, null, 1, 10, query);

        result.Items.Should().HaveCount(1);
        result.Items.Single().EmployeeId.Should().Be("E001");
    }

    // ── 狀態三類篩選（2026-12-08 T1）─────────────────────────────────────────

    // E001 已過期（2020 取證、Years=1）；E002 未過期（上月取證、Years=1）；
    // E003 資料不齊（無單身）；E004 無年限（上月取證、Years=null、Hours=null）
    private static Mock<ITrainingRepository> BuildStatusRepo()
    {
        var headers = new List<TrainingHeader>
        {
            new() { EmployeeId = "E001", LicenseType = "1.1", Hours = 8, Years = 1 },
            new() { EmployeeId = "E002", LicenseType = "1.1", Hours = 8, Years = 1 },
            new() { EmployeeId = "E003", LicenseType = "1.1", Hours = 8, Years = 1 },
            new() { EmployeeId = "E004", LicenseType = "1.1", Hours = null, Years = null },
        };
        var repo = new Mock<ITrainingRepository>();
        repo.Setup(r => r.GetHeadersAsync(It.IsAny<string?>(), It.IsAny<string?>(), default)).ReturnsAsync(headers);
        repo.Setup(r => r.GetDetailsAsync(It.IsAny<string>(), "1.1", default)).ReturnsAsync(new List<TrainingDetail>());
        repo.Setup(r => r.GetDetailsAsync("E001", "1.1", default)).ReturnsAsync(new List<TrainingDetail>
        {
            new() { EmployeeId = "E001", LicenseType = "1.1", TrainingDate = new DateTime(2020, 1, 1), TrainingType = 1, Hours = 0m }
        });
        foreach (var id in new[] { "E002", "E004" })
            repo.Setup(r => r.GetDetailsAsync(id, "1.1", default)).ReturnsAsync(new List<TrainingDetail>
            {
                new() { EmployeeId = id, LicenseType = "1.1", TrainingDate = DateTime.Today.AddMonths(-1), TrainingType = 1, Hours = 0m }
            });
        return repo;
    }

    [Theory]
    [InlineData(new[] { ExpiryFilter.已過期 }, new[] { "E001" })]
    [InlineData(new[] { ExpiryFilter.未過期 }, new[] { "E002", "E004" })]
    [InlineData(new[] { ExpiryFilter.資料不齊 }, new[] { "E003" })]
    [InlineData(new[] { ExpiryFilter.已過期, ExpiryFilter.資料不齊 }, new[] { "E001", "E003" })]
    [InlineData(new ExpiryFilter[0], new[] { "E001", "E002", "E003", "E004" })]
    [InlineData(new[] { ExpiryFilter.已過期, ExpiryFilter.未過期, ExpiryFilter.資料不齊 }, new[] { "E001", "E002", "E003", "E004" })]
    public async Task GetHeaders_Statuses_Filters(ExpiryFilter[] statuses, string[] expectedIds)
    {
        var query = new TrainingSearchQuery { Statuses = statuses.ToList() };
        var result = await BuildSvc(BuildStatusRepo().Object).GetHeadersAsync(null, null, 1, 10, query);
        result.Items.Select(x => x.EmployeeId).Should().BeEquivalentTo(expectedIds);
    }

    [Fact]
    public async Task GetHeaders_Statuses_CombinesWithUnmetHours()
    {
        var query = new TrainingSearchQuery { Statuses = new() { ExpiryFilter.未過期 }, UnmetHoursOnly = true };
        var result = await BuildSvc(BuildStatusRepo().Object).GetHeadersAsync(null, null, 1, 10, query);
        result.Items.Select(x => x.EmployeeId).Should().BeEquivalentTo(new[] { "E002" });
    }

    [Fact]
    public void Statuses_AllOrDuplicates_NotActive()
    {
        new TrainingSearchQuery
        {
            Statuses = new() { ExpiryFilter.已過期, ExpiryFilter.未過期, ExpiryFilter.資料不齊 }
        }.IsAdvancedActive.Should().BeFalse();

        var dup = new TrainingSearchQuery { Statuses = new() { ExpiryFilter.已過期, ExpiryFilter.已過期 } };
        dup.EffectiveStatuses.Should().BeEquivalentTo(new[] { ExpiryFilter.已過期 });
        dup.IsAdvancedActive.Should().BeTrue();

        new TrainingSearchQuery().EffectiveStatuses.Should().BeNull();
        var empty = new TrainingSearchQuery { Statuses = new() };
        empty.EffectiveStatuses.Should().BeNull();
        empty.IsAdvancedActive.Should().BeFalse();
    }

    // ── 雲端檔案 ID 與「檢視附件」守門（2026-12-08 T2）──────────────────────────

    private const string DriveId = "1mlxekDWnQ-OrcSo_nKTviwdezXnh5Su2";
    private const string DriveId2 = "2zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz";
    private static string DriveUrlOf(string id) => $"https://drive.google.com/file/d/{id}/view?usp=drive_link";

    // E001 有檔案、E002 無檔案
    private static Mock<ITrainingRepository> BuildDriveRepo()
    {
        var headers = new List<TrainingHeader>
        {
            new() { EmployeeId = "E001", LicenseType = "1.1", Hours = 8, Years = 1, DriveFileId = DriveId },
            new() { EmployeeId = "E002", LicenseType = "1.1", Hours = 8, Years = 1, DriveFileId = null },
        };
        var repo = new Mock<ITrainingRepository>();
        repo.Setup(r => r.GetHeadersAsync(It.IsAny<string?>(), It.IsAny<string?>(), default)).ReturnsAsync(headers);
        repo.Setup(r => r.GetDetailsAsync(It.IsAny<string>(), "1.1", default)).ReturnsAsync(new List<TrainingDetail>());
        repo.Setup(r => r.GetHeaderAsync("E001", "1.1", true, default)).ReturnsAsync(headers[0]);
        return repo;
    }

    [Fact]
    public async Task GetHeaders_WithPermission_ReturnsDriveFileId()
    {
        var result = await BuildSvc(BuildDriveRepo().Object).GetHeadersAsync(null, null, 1, 10, null, canViewAttachment: true);
        result.Items.Single(x => x.EmployeeId == "E001").DriveFileId.Should().Be(DriveId);
    }

    [Fact]
    public async Task GetHeaders_NoPermission_MasksDriveFileId()
    {
        var result = await BuildSvc(BuildDriveRepo().Object).GetHeadersAsync(null, null, 1, 10);
        result.Items.Should().HaveCount(2);
        result.Items.Should().OnlyContain(x => x.DriveFileId == null);
    }

    [Theory]
    [InlineData(true, "E001")]
    [InlineData(false, "E002")]
    public async Task GetHeaders_HasDriveFile_Filters(bool has, string expectedId)
    {
        var query = new TrainingSearchQuery { HasDriveFile = has };
        var result = await BuildSvc(BuildDriveRepo().Object).GetHeadersAsync(null, null, 1, 10, query, canViewAttachment: true);
        result.Items.Select(x => x.EmployeeId).Should().BeEquivalentTo(new[] { expectedId });
    }

    [Fact]
    public async Task GetHeaders_HasDriveFile_IgnoredWithoutPermission()
    {
        var query = new TrainingSearchQuery { HasDriveFile = true };
        var result = await BuildSvc(BuildDriveRepo().Object).GetHeadersAsync(null, null, 1, 10, query);
        result.Items.Should().HaveCount(2);
        query.HasDriveFile.Should().BeNull();   // 匯出條件文字不得洩漏此條件
    }

    [Fact]
    public void TrainingSearchQuery_HasDriveFile_ActivatesAdvanced()
    {
        new TrainingSearchQuery { HasDriveFile = false }.IsAdvancedActive.Should().BeTrue();
    }

    [Fact]
    public async Task GetHeader_Permission_ControlsDriveFileId()
    {
        var svc = BuildSvc(BuildDriveRepo().Object);
        (await svc.GetHeaderAsync("E001", "1.1", canViewAttachment: true)).DriveFileId.Should().Be(DriveId);
        (await svc.GetHeaderAsync("E001", "1.1")).DriveFileId.Should().BeNull();
    }

    private static (Mock<ITrainingRepository> repo, Mock<ILicenseRepository> lic, List<TrainingHeader> added) BuildCreateMocks()
    {
        var added = new List<TrainingHeader>();
        var lic = new Mock<ILicenseRepository>();
        lic.Setup(r => r.GetByIdAsync(It.IsAny<string>(), default))
            .ReturnsAsync((string id, CancellationToken _) => new LicenseMaster { LicenseType = id, Description = "T", Hours = 8, Years = 2 });
        var repo = new Mock<ITrainingRepository>();
        repo.Setup(r => r.HeaderExistsAsync(It.IsAny<string>(), It.IsAny<string>(), default)).ReturnsAsync(false);
        repo.Setup(r => r.GetHeaderLicenseTypesByPrefixAsync(It.IsAny<string>(), It.IsAny<string>(), default))
            .ReturnsAsync(new List<string>());
        repo.Setup(r => r.AddHeaderAsync(It.IsAny<TrainingHeader>(), default))
            .Callback((TrainingHeader h, CancellationToken _) => added.Add(h)).Returns(Task.CompletedTask);
        return (repo, lic, added);
    }

    [Fact]
    public async Task CreateHeader_WithPermission_StoresParsedId()
    {
        var (repo, lic, added) = BuildCreateMocks();
        var dto = await BuildSvc(repo.Object, lic.Object).CreateHeaderAsync(
            new CreateTrainingHeaderRequest("E001", "1.1", null, null, DriveFileId: DriveUrlOf(DriveId)), canViewAttachment: true);
        added.Single().DriveFileId.Should().Be(DriveId);
        dto.DriveFileId.Should().Be(DriveId);
    }

    [Fact]
    public async Task CreateHeader_NoPermission_StoresNull()
    {
        var (repo, lic, added) = BuildCreateMocks();
        var dto = await BuildSvc(repo.Object, lic.Object).CreateHeaderAsync(
            new CreateTrainingHeaderRequest("E001", "1.1", null, null, DriveFileId: DriveUrlOf(DriveId)));
        added.Single().DriveFileId.Should().BeNull();
        dto.DriveFileId.Should().BeNull();
    }

    [Fact]
    public async Task CreateOtherHeader_WithPermission_StoresParsedId()
    {
        var (repo, lic, added) = BuildCreateMocks();
        await BuildSvc(repo.Object, lic.Object).CreateHeaderAsync(
            new CreateTrainingHeaderRequest("E001", "99", "自訂", null, IsOther: true, DriveFileId: DriveId), canViewAttachment: true);
        added.Single().DriveFileId.Should().Be(DriveId);
    }

    private static (TrainingService svc, TrainingHeader header) BuildUpdateSvc()
    {
        var header = new TrainingHeader { EmployeeId = "E001", LicenseType = "1.1", Hours = 8, Years = 1, Remark = "old", DriveFileId = DriveId };
        var repo = new Mock<ITrainingRepository>();
        repo.Setup(r => r.GetHeaderAsync("E001", "1.1", true, default)).ReturnsAsync(header);
        repo.Setup(r => r.UpdateHeaderAsync(It.IsAny<TrainingHeader>(), default)).Returns(Task.CompletedTask);
        return (BuildSvc(repo.Object), header);
    }

    [Fact]
    public async Task UpdateHeader_NullDriveFileId_Keeps()
    {
        var (svc, header) = BuildUpdateSvc();
        await svc.UpdateHeaderAsync(new UpdateTrainingHeaderRequest("E001", "1.1", "new", null), canViewAttachment: true);
        header.DriveFileId.Should().Be(DriveId);
        header.Remark.Should().Be("new");
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task UpdateHeader_EmptyDriveFileId_Clears(string value)
    {
        var (svc, header) = BuildUpdateSvc();
        var dto = await svc.UpdateHeaderAsync(new UpdateTrainingHeaderRequest("E001", "1.1", "new", null, value), canViewAttachment: true);
        header.DriveFileId.Should().BeNull();
        dto.DriveFileId.Should().BeNull();
    }

    [Fact]
    public async Task UpdateHeader_NewDriveFileId_Replaces()
    {
        var (svc, header) = BuildUpdateSvc();
        var dto = await svc.UpdateHeaderAsync(
            new UpdateTrainingHeaderRequest("E001", "1.1", "new", null, DriveUrlOf(DriveId2)), canViewAttachment: true);
        header.DriveFileId.Should().Be(DriveId2);
        dto.DriveFileId.Should().Be(DriveId2);
    }

    // Validator 未掛入 HTTP 管線，Service 是實際的格式守門點：丟 ArgumentException 由 Controller 轉 400
    [Fact]
    public async Task CreateAndUpdate_UnparseableDriveFileId_ThrowsArgumentException()
    {
        var (repo, lic, added) = BuildCreateMocks();
        await Assert.ThrowsAsync<ArgumentException>(() => BuildSvc(repo.Object, lic.Object).CreateHeaderAsync(
            new CreateTrainingHeaderRequest("E001", "1.1", null, null, DriveFileId: "not a link!"), canViewAttachment: true));
        added.Should().BeEmpty();

        var (svc, header) = BuildUpdateSvc();
        await Assert.ThrowsAsync<ArgumentException>(() => svc.UpdateHeaderAsync(
            new UpdateTrainingHeaderRequest("E001", "1.1", "new", null, "not a link!"), canViewAttachment: true));
        header.DriveFileId.Should().Be(DriveId);
        header.Remark.Should().Be("old");   // 驗證失敗不得留下部分修改
    }

    [Theory]
    [InlineData("")]
    [InlineData("2zzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzzz")]
    public async Task UpdateHeader_NoPermission_KeepsDriveFileId(string value)
    {
        var (svc, header) = BuildUpdateSvc();
        var dto = await svc.UpdateHeaderAsync(new UpdateTrainingHeaderRequest("E001", "1.1", "new", null, value));
        header.DriveFileId.Should().Be(DriveId);   // 無權限者不得清掉或改寫既有 ID
        header.Remark.Should().Be("new");
        dto.DriveFileId.Should().BeNull();
    }
}
