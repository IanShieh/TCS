using FluentValidation;
using TCS.Core.DTOs.Requests;
using TCS.Core.Helpers;

namespace TCS.Core.Validators.Training;

/// <summary>修改受訓單頭驗證（§9）— 僅允許改 Remark</summary>
public class UpdateTrainingHeaderValidator : AbstractValidator<UpdateTrainingHeaderRequest>
{
    public UpdateTrainingHeaderValidator()
    {
        RuleFor(x => x.Remark)
            .MaximumLength(70).WithMessage("備註不可超過 70 字元")
            .Must(ValidatorHelpers.IsSafe).WithMessage("備註含有不允許的字元")
            .When(x => x.Remark is not null);

        RuleFor(x => x.DriveFileId)
            .Must(v => DriveFileIdParser.TryParse(v, out _))
            .WithMessage("證照檔案需為 Google Drive 檔案網址或檔案 ID");
    }
}
