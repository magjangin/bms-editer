using System;
using System.Collections.Generic;
using System.Linq;

namespace bms_editer.Services;

// 같은 값끼리 원래 순서를 지키는 정렬.
//
// "같은 자리면 뒤에 적힌 것이 이긴다"는 규칙이 걸린 목록에 쓴다. List.Sort 는 원소가 16개를 넘으면
// 같은 값끼리의 순서를 지키지 않는다.
internal static class StableSort
{
    // 이미 정렬돼 있으면 받은 목록을 그대로 돌려준다. 파일에서 읽은 줄은 대부분 그렇다.
    public static List<T> By<T>(List<T> items, Func<T, double> key)
    {
        for (var i = 1; i < items.Count; i++)
        {
            if (key(items[i]).CompareTo(key(items[i - 1])) < 0)
                return items.OrderBy(key).ToList();
        }

        return items;
    }
}
