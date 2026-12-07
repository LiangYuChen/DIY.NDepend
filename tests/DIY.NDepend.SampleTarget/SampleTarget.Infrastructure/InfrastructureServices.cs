using SampleTarget.Domain;

namespace SampleTarget.Infrastructure
{
    public class ComplexOrderProcessor : BadNamedRepository
    {
        // Intentional public instance field -> ND3006
        public string LastStatus = string.Empty;

        public string GetItem(int id) => $"Item-{id}";

        // High CC (>15), deep nesting (>4), boxing/unboxing -> ND1001, ND1005, ND7001, ND7002
        public int ProcessOrder(int tier, int qty, bool rush, bool vip, bool international, bool coupon, bool gift)
        {
            var score = 0;
            object boxedTier = tier; // boxing
            int unboxed = (int)boxedTier; // unboxing

            if (unboxed > 0)
            {
                if (qty > 10)
                {
                    if (rush)
                    {
                        if (vip)
                        {
                            if (international)
                            {
                                score += 100;
                            }
                            else
                            {
                                score += 50;
                            }
                        }
                        else if (coupon)
                        {
                            score += 25;
                        }
                    }
                    else if (gift)
                    {
                        score += 15;
                    }
                }
                else if (qty == 5 || qty == 6 || qty == 7)
                {
                    score += 10;
                }
            }

            switch (tier)
            {
                case 1: score += 1; break;
                case 2: score += 2; break;
                case 3: score += 3; break;
                case 4: score += 4; break;
                case 5: score += 5; break;
                default: score += 0; break;
            }

            if (vip && rush || international && coupon)
            {
                score += 9;
            }

            LastStatus = $"Processed:{score}";
            return score;
        }
    }

    // Disjoint methods & fields -> high LCOMHS (ND1007)
    public class DisjointGodService
    {
        private int _f1;
        private int _f2;
        private int _f3;
        private int _f4;

        public int M1() => _f1;
        public void M2(int v) => _f1 = v;
        public int M3() => _f2;
        public void M4(int v) => _f2 = v;
        public int M5() => _f3;
        public void M6(int v) => _f3 = v;
        public int M7() => _f4;
        public void M8(int v) => _f4 = v;
    }
}

namespace SampleTarget.Infrastructure.Alpha
{
    public class AlphaComponent
    {
        public int Compute(SampleTarget.Infrastructure.Beta.BetaComponent beta) => beta.Value + 1;
    }
}

namespace SampleTarget.Infrastructure.Beta
{
    public class BetaComponent
    {
        public int Value => 10;
        public int Mirror(SampleTarget.Infrastructure.Alpha.AlphaComponent alpha) => alpha.GetHashCode();
    }
}
