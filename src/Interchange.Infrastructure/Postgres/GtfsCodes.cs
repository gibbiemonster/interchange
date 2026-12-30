// Copyright 2026 gibbiemonster
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

using Interchange.Domain.Schedule;
using Interchange.Domain.Schedule.Timetable;

namespace Interchange.Infrastructure.Postgres;

internal static class GtfsCodes
{
    public static BoardingRule Boarding(int code) => code switch
    {
        1 => BoardingRule.None,
        2 => BoardingRule.PhoneAgency,
        3 => BoardingRule.CoordinateWithDriver,
        _ => BoardingRule.Regular,
    };

    public static int BoardingCode(BoardingRule rule) => rule switch
    {
        BoardingRule.None => 1,
        BoardingRule.PhoneAgency => 2,
        BoardingRule.CoordinateWithDriver => 3,
        _ => 0,
    };

    public static LocationType Location(int code) => code switch
    {
        1 => LocationType.Station,
        2 => LocationType.EntranceExit,
        3 => LocationType.GenericNode,
        4 => LocationType.BoardingArea,
        _ => LocationType.Stop,
    };

    public static bool? YesNo(int? code) => code switch { 1 => true, 2 => false, _ => null };

    public static CalendarExceptionType CalendarException(int code) => code == 1 ? CalendarExceptionType.Added : CalendarExceptionType.Removed;
}
