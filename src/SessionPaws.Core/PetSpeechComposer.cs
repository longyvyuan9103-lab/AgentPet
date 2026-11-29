namespace SessionPaws.Core;

public sealed class PetSpeechComposer
{
    public string Compose(
        ActivityKind activity,
        SessionPawsSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var customPhrase = FindCustomPhrase(settings.CustomStatusLines, activity);
        var phrase = customPhrase ?? (settings.Tone, activity) switch
        {
            (SpeechTone.Concise, ActivityKind.Thinking) => "思考中",
            (SpeechTone.Concise, ActivityKind.Working) => "工作中",
            (SpeechTone.Concise, ActivityKind.Waiting) => "等你操作",
            (SpeechTone.Concise, ActivityKind.Done) => "已完成",
            (SpeechTone.Concise, ActivityKind.Error) => "出错了",
            (SpeechTone.Concise, ActivityKind.Limit) => "额度不足",
            (SpeechTone.Gentle, ActivityKind.Thinking) => "让我再想一想呀",
            (SpeechTone.Gentle, ActivityKind.Working) => "我在认真处理中",
            (SpeechTone.Gentle, ActivityKind.Waiting) => "需要你来看一下",
            (SpeechTone.Gentle, ActivityKind.Done) => "已经顺利完成啦",
            (SpeechTone.Gentle, ActivityKind.Error) => "这里好像出了点问题",
            (SpeechTone.Gentle, ActivityKind.Limit) => "额度快不够了",
            (SpeechTone.Playful, ActivityKind.Thinking) => "脑子转起来啦！",
            (SpeechTone.Playful, ActivityKind.Working) => "开工开工！",
            (SpeechTone.Playful, ActivityKind.Waiting) => "轮到你来点一下啦",
            (SpeechTone.Playful, ActivityKind.Done) => "搞定，收工！",
            (SpeechTone.Playful, ActivityKind.Error) => "哎呀，翻车了",
            (SpeechTone.Playful, ActivityKind.Limit) => "钱包见底啦",
            (SpeechTone.Professional, ActivityKind.Thinking) => "正在分析",
            (SpeechTone.Professional, ActivityKind.Working) => "正在处理",
            (SpeechTone.Professional, ActivityKind.Waiting) => "等待确认",
            (SpeechTone.Professional, ActivityKind.Done) => "任务已完成",
            (SpeechTone.Professional, ActivityKind.Error) => "处理失败",
            (SpeechTone.Professional, ActivityKind.Limit) => "账户额度不足",
            (SpeechTone.Dry, ActivityKind.Thinking) => "想。",
            (SpeechTone.Dry, ActivityKind.Working) => "干活中。",
            (SpeechTone.Dry, ActivityKind.Waiting) => "等你。",
            (SpeechTone.Dry, ActivityKind.Done) => "完事。",
            (SpeechTone.Dry, ActivityKind.Error) => "坏了。",
            (SpeechTone.Dry, ActivityKind.Limit) => "没额度了。",
            _ => "待机中",
        };

        var name = string.IsNullOrWhiteSpace(settings.Nickname)
            ? string.Empty
            : $"{settings.Nickname.Trim()}，";
        var suffix = string.IsNullOrWhiteSpace(settings.CustomSuffix)
            ? string.Empty
            : $" {settings.CustomSuffix.Trim()}";
        return $"{name}{phrase}{suffix}";
    }

    private static string? FindCustomPhrase(string customStatusLines, ActivityKind activity)
    {
        if (string.IsNullOrWhiteSpace(customStatusLines))
        {
            return null;
        }

        foreach (var rawLine in customStatusLines.Split('\n'))
        {
            var line = rawLine.Trim();
            var separator = line.IndexOf('=');
            if (separator <= 0)
            {
                continue;
            }

            var key = line[..separator].Trim();
            var canonical = Enum.GetNames<ActivityKind>()
                .FirstOrDefault(name => string.Equals(
                    name,
                    key,
                    StringComparison.OrdinalIgnoreCase));
            if (canonical is not null &&
                Enum.Parse<ActivityKind>(canonical, ignoreCase: true) == activity)
            {
                var value = line[(separator + 1)..].Trim();
                return string.IsNullOrWhiteSpace(value)
                    ? null
                    : value[..Math.Min(value.Length, 80)];
            }
        }

        return null;
    }
}
