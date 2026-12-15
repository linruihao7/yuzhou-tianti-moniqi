using System.Security.Cryptography;
using System.Text.Json;

namespace Cosmos.Core;

// S5 annual digests seal immutable prefixes once. The complete station is
// still in every disk snapshot, including its old shift and cargo ledgers.
// Neither reading a digest nor looking at a station may advance these cursors.
public sealed partial class World
{
    private byte[] _stationSeal=new byte[32];
    private int _closedStationEvents,_closedStationOrders,_closedStationResults,_closedStationReports,
        _closedStationFlights,_closedStationCrew;

    private void SealStationHistory(OrbitalStation s)
    {
        int reports=Math.Max(0,s.Letters.Count-1);
        int flights=_closedStationFlights;
        // The next flight can overtake an earlier consignment. Stop before
        // the first active item, not at the last completed item.
        while(flights<s.Flights.Count&&!s.Flights[flights].Active)flights++;
        int crew=_closedStationCrew;
        while(crew<s.Roster.Count&&s.Roster[crew].Returned>0)crew++;
        if(reports==_closedStationReports&&flights==_closedStationFlights&&crew==_closedStationCrew&&
            s.Results.Count==_closedStationResults&&s.Requests.Count==_closedStationOrders&&
            _stationHistory.Count==_closedStationEvents)return;
        using var stream=new MemoryStream();
        stream.Write(_stationSeal);
        JsonSerializer.Serialize(stream,new
        {
            Events=_stationHistory.Skip(_closedStationEvents),Orders=s.Requests.Skip(_closedStationOrders),
            Results=s.Results.Skip(_closedStationResults),Reports=s.Letters.Skip(_closedStationReports).Take(reports-_closedStationReports),
            Flights=s.Flights.Skip(_closedStationFlights).Take(flights-_closedStationFlights),
            Crew=s.Roster.Skip(_closedStationCrew).Take(crew-_closedStationCrew)
        });
        _stationSeal=SHA256.HashData(stream.GetBuffer().AsSpan(0,(int)stream.Length));
        _closedStationEvents=_stationHistory.Count;_closedStationOrders=s.Requests.Count;_closedStationResults=s.Results.Count;
        _closedStationReports=reports;_closedStationFlights=flights;_closedStationCrew=crew;
    }

    private object HavenStationDigest()
    {
        if(Outpost is not {} s)return StationSnapshot();
        return new
        {
            s.Id,s.Partner,s.Owner,s.Ally,s.Style,s.ProposedAt,s.Modules,s.LastFix,s.LastCertificate,s.Supply,s.Food,s.Spares,
            s.Consumed,s.UsedParts,s.Cost,s.FoodCost,s.OwnerPaid,s.Conserving,s.Abandoned,s.AbandonedAt,s.Rotations,
            s.Generated,s.UsedPower,s.Curtailed,s.Battery,s.Throughput,s.Research,s.Observations,s.Signals,
            Seal=_stationSeal,History=_stationHistory.Skip(_closedStationEvents),Orders=s.Requests.Skip(_closedStationOrders),
            Results=s.Results.Skip(_closedStationResults),Reports=s.Letters.Skip(_closedStationReports),
            Flights=s.Flights.Skip(_closedStationFlights),Crew=s.Roster.Skip(_closedStationCrew),
            LegacyRelays,StationReason,NextStationEvent,Bids=_stationBids,
            Review=_stationReview,Service=_stationService,Letter=_stationLetter,Tick=_stationTick,Sequence=_stationSequence,
            Outputs=_stationOutputs,TripId=_stationTripId,OrderId=_stationOrderId
        };
    }
}
