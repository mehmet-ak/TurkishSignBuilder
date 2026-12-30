using System;
using System.Collections.Generic;
using Colossal.UI.Binding;
using TurkishSignBuilder.Topology;

namespace TurkishSignBuilder.Systems
{
    /// <summary>Paneldeki yol okuma düğmeleri. Adlar UI/src/bindings.ts ile aynı olmalıdır.</summary>
    public enum RoadReadAction
    {
        /// <summary>Haritadan yol seçme modunu açar veya kapatır.</summary>
        Pick,

        /// <summary>Seçili tabelanın önündeki yolu okur.</summary>
        FromSign,

        /// <summary>Aynı noktayı karşı yönde okur.</summary>
        Flip,

        /// <summary>Sonucu kapatır.</summary>
        Close,
    }

    /// <summary>Son yol okumasının sonucu.</summary>
    internal sealed class RoadReading
    {
        public RoadAheadReport Report { get; }
        public bool LeftHandTraffic { get; }

        public RoadReading(RoadAheadReport report, bool leftHandTraffic)
        {
            Report = report;
            LeftHandTraffic = leftHandTraffic;
        }

        /// <summary>Tabelanın durduğu taraftaki ilçe; o tarafta ilçe yoksa karşıdaki.</summary>
        public string District => LeftHandTraffic ? Report.Road.Districts.Left ?? Report.Road.Districts.Right : Report.Road.Districts.Right ?? Report.Road.Districts.Left;

        /// <summary>İlçe sınırından geçen yolun karşı tarafındaki ilçe; sınırda değilse null.</summary>
        public string OppositeDistrict
        {
            get
            {
                var opposite = LeftHandTraffic ? Report.Road.Districts.Right : Report.Road.Districts.Left;
                return opposite == District ? null : opposite;
            }
        }
    }

    /// <summary>RoadReading'i UI'a yazar. Alan adları UI/src/bindings.ts içindeki RoadReport ile aynı olmalıdır.</summary>
    internal sealed class RoadReadingWriter : IWriter<RoadReading>
    {
        public void Write(IJsonWriter writer, RoadReading value)
        {
            if (value == null)
            {
                writer.WriteNull();
                return;
            }

            var report = value.Report;
            var edge = report.Road.Edge;
            writer.TypeBegin(typeof(RoadReading).FullName);
            Write(writer, "roadName", edge.RoadName ?? edge.StructureName);
            Write(writer, "isCustomName", edge.IsCustomName);
            Write(writer, "isHighway", report.Road.Has(RoadEdgeFlags.Highway));
            Write(writer, "isDivided", report.Road.Has(RoadEdgeFlags.Divided));
            Write(writer, "lanes", report.Road.Lanes);
            Write(writer, "opposingLanes", report.Road.OpposingLanes);
            Write(writer, "speedLimit", Round(edge.SpeedLimit));
            Write(writer, "district", value.District);
            Write(writer, "oppositeDistrict", value.OppositeDistrict);

            Write(writer, "decision", report.Decision.ToString());
            Write(writer, "decisionDistance", Round(report.DecisionDistance));
            Write(writer, "isNearJunction", report.Has(RoadAheadFlags.NearJunction));
            Write(writer, "isInsideRoundabout", report.Has(RoadAheadFlags.InsideRoundabout));
            Write(writer, "isClosedLoop", report.Has(RoadAheadFlags.ClosedLoop));
            Write(writer, "isWrongWay", report.Has(RoadAheadFlags.WrongWay));

            WriteDestinations(writer, "ahead", report.Ahead);
            writer.PropertyName("exits");
            writer.ArrayBegin((uint)report.Exits.Count);
            foreach (var exit in report.Exits)
            {
                writer.TypeBegin(typeof(RoadExit).FullName);
                Write(writer, "direction", exit.Direction.ToString());
                Write(writer, "role", exit.Role.ToString());
                Write(writer, "roadName", exit.RoadName ?? exit.Step.Edge.StructureName);
                Write(writer, "isCustomName", exit.Step.Edge.IsCustomName);
                Write(writer, "distance", Round(exit.Distance));
                Write(writer, "isTruncated", exit.IsTruncated);
                WriteDestinations(writer, "destinations", exit.Destinations);
                writer.TypeEnd();
            }

            writer.ArrayEnd();
            writer.TypeEnd();
        }

        private static void WriteDestinations(IJsonWriter writer, string name, IReadOnlyList<RoadDestination> destinations)
        {
            writer.PropertyName(name);
            writer.ArrayBegin((uint)destinations.Count);
            foreach (var destination in destinations)
            {
                writer.TypeBegin(typeof(RoadDestination).FullName);
                Write(writer, "kind", destination.Kind.ToString());
                Write(writer, "name", destination.Name);
                Write(writer, "isCustomName", destination.IsCustomName);
                Write(writer, "distance", Round(destination.Distance));
                Write(writer, "length", Round(destination.Length));
                Write(writer, "isShortest", destination.IsShortest);
                writer.TypeEnd();
            }

            writer.ArrayEnd();
        }

        private static int Round(float value) => (int)Math.Round(value);

        /// <summary>Bilinmeyen ad boş metin olarak gider.</summary>
        private static void Write(IJsonWriter writer, string name, string value)
        {
            writer.PropertyName(name);
            writer.Write(value ?? string.Empty);
        }

        private static void Write(IJsonWriter writer, string name, int value)
        {
            writer.PropertyName(name);
            writer.Write(value);
        }

        private static void Write(IJsonWriter writer, string name, bool value)
        {
            writer.PropertyName(name);
            writer.Write(value);
        }
    }
}
