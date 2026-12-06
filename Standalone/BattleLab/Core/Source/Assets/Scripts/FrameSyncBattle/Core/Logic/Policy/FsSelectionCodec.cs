namespace FrameSyncBattle
{
    /// <summary>
    /// returnCode 的唯一编码/解码出口。
    ///
    /// 协议（见总体方案 §1.2）：
    /// <code>
    /// wireCode = 100 + payload
    /// payload  = wireCode % 100       // Core 侧各 AfterResponse 一律这样解码
    /// 0         = 未响应哨兵（不是合法 payload）
    /// </code>
    /// 之所以必须集中在这里：Core 里 payload 实际有多个族（候选下标 / 左右动作 / 枚举值 / 稀有度 / 纯确认），
    /// 一旦让策略或 UI 各自手写 "+100"，EnumChoice 与 Select 就会串味（枚举值被当成下标）。
    ///
    /// 注意：returnCode 0 到不了 AfterResponse —— FsGameBlockCallbackResult.GetBlockReturnValue()
    /// 对 stopBlock 返回 Mathf.Max(1, rtnData)，会把 0 夹成 1。所以"第 0 个选项"必须编码成 100。
    /// </summary>
    public static class FsSelectionCodec
    {
        /// <summary>payload 基数：wireCode = PayloadBase + payload。</summary>
        public const int PayloadBase = 100;

        /// <summary>
        /// 把策略返回的"值"编码成 BlockReturn。
        /// </summary>
        /// <param name="kind">决策种类。</param>
        /// <param name="value">
        /// Select/EnumChoice：候选 slot 或枚举值；Confirm/AllBegin 忽略。
        /// </param>
        public static int Encode(FsSelectionKind kind, int value)
        {
            switch (kind)
            {
                case FsSelectionKind.AllBegin:
                    return 0;
                case FsSelectionKind.Confirm:
                    return PayloadBase;
                default:
                    if (value < 0) value = 0;
                    return PayloadBase + value;
            }
        }

        /// <summary>
        /// 按「候选对象」编码，而不是按候选在列表里的位置编码。
        ///
        /// 为什么必须有这个入口：payload 有两族 ——
        /// - Select：payload = 候选下标，且 Builder 会把 Slot 写成同一个下标，两种写法等价；
        /// - EnumChoice：payload = 枚举值，Slot 存的是枚举值（如 BattleUpgradeType 的 1/4），
        ///   此时把「位置」当 payload 编码就会得到 100/101，而不是 101/104。
        ///
        /// 所以策略层一律走本方法：先定位到候选，再由候选自己的 Slot 决定 wire payload。
        /// </summary>
        public static int EncodeOption(FsSelectionKind kind, FsSelectionOption option)
        {
            // 这两类没有 payload 语义，交给 Encode 统一处理（AllBegin=0 / Confirm=100）。
            if (kind == FsSelectionKind.AllBegin || kind == FsSelectionKind.Confirm)
                return Encode(kind, 0);

            if (option == null) return Encode(kind, 0);
            return Encode(kind, option.Slot);
        }

        /// <summary>
        /// 把 BlockReturn 逆向解出 payload（slot 或枚举值）。
        /// </summary>
        /// <returns>payload；code &lt;= 0（未响应/非法）返回 -1。</returns>
        public static int Decode(FsSelectionKind kind, int code)
        {
            switch (kind)
            {
                case FsSelectionKind.AllBegin:
                case FsSelectionKind.Confirm:
                    return 0; // 这两类没有 payload 语义
                default:
                    if (code <= 0) return -1;
                    return code % PayloadBase;
            }
        }

        /// <summary>该 returnCode 是否可作为"已响应"信号（Core 侧的判据是 BlockReturn != 0）。</summary>
        public static bool IsValidResponse(FsSelectionKind kind, int code)
        {
            if (kind == FsSelectionKind.AllBegin) return code >= 0;
            return code > 0;
        }

        /// <summary>把 slot 夹到 [0, count-1]；count&lt;=0 返回 0。</summary>
        public static int ClampSlot(int slot, int count)
        {
            if (count <= 0) return 0;
            if (slot < 0) return 0;
            if (slot >= count) return count - 1;
            return slot;
        }

        /// <summary>编码并做一次兜底夹取：策略给出越界 slot 时不会产生非法 code。</summary>
        public static int EncodeClamped(FsSelectionKind kind, int value, int count)
        {
            switch (kind)
            {
                case FsSelectionKind.AllBegin:
                case FsSelectionKind.Confirm:
                    return Encode(kind, 0);
                default:
                    return Encode(kind, ClampSlot(value, count));
            }
        }
    }
}
