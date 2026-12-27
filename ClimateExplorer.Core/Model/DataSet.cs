namespace ClimateExplorer.Core.Model;

using System.Text.Json.Serialization;
using ClimateExplorer.Core.DataPreparation;
using ClimateExplorer.Core.Interface;
using ClimateExplorer.Core.ViewModel;
using static ClimateExplorer.Core.Enums;

public class DataSet : ICachedData
{
    private double? mean;
    public DataSet()
    {
        DataRecords = [];
    }

    public BinGranularities BinGranularity { get; set; }

    // TODO: This will go (replaced by BinGranularity)
    public DataResolution Resolution { get; set; }
    public GeographicalEntity? GeographicalEntity { get; set; }
    public MeasurementDefinitionViewModel? MeasurementDefinition { get; set; }
    public DataType DataType
    {
        get { return MeasurementDefinition!.DataType; }
    }

    public DataAdjustment? DataAdjustment
    {
        get { return MeasurementDefinition!.DataAdjustment; }
    }

    // Used when doing multi-location series like "Temperature by latitude".
    public List<Location>? Locations { get; set; }

    public IList<BinnedRecord> DataRecords { get; set; }

    /// <summary>
    /// Whether at least one bin in <see cref="DataRecords"/> combined more than one raw data record. False
    /// means every <see cref="SeriesAggregationOptions"/> function would have produced the same values, e.g.
    /// because the source data is already at the requested bin granularity (yearly data binned by year) -
    /// so the UI can treat the aggregation choice as inert and disable it.
    /// </summary>
    public bool AggregationApplied { get; set; }

    public DataRecord[]? RawDataRecords { get; set; }

    public List<DataSetMetadata>? SourceMetadata { get; set; }

    public short? StartYear
    {
        get
        {
            if (!DataRecords.Any())
            {
                return null;
            }

            switch (Resolution)
            {
                case DataResolution.Daily:
                    // Return the first year that has a data record for January 1st, regardless of whether
                    // that data record has a value or not (this is different to the Yearly behaviour, not sure
                    // whether it's intentional)
                    return DataRecords.OrderBy(x => x.BinId).First(x => x.BinId.Contains("m01d01")).Year;

                case DataResolution.Weekly:
                    return DataRecords.Where(x => x.Value.HasValue).OrderBy(x => x.Year).First().Year;

                case DataResolution.Monthly:
                    // Return the first year that has a data record in January, regardless of whether that data
                    // record has a value or not (this is different to the Yearly behaviour, not sure whether
                    // it's intentional)
                    return DataRecords.OrderBy(x => x.BinId).First(x => x.BinId.Contains("m01")).Year;

                case DataResolution.Yearly:
                    // Return first year that has a data record that has a value
                    return DataRecords.OrderBy(x => x.Year).SkipWhile(x => !x.Value.HasValue).First().Year;

                default:
                    throw new NotImplementedException($"Resolution {Resolution}");
            }
        }
    }

    public short? Year { get; set; }

    [JsonIgnore]
    public List<short?> Years
    {
        get
        {
            if (Year != null)
            {
                return [Year.Value];
            }

            return
                DataRecords
                .Where(x => x.Value != null)
                .Select(x => x.Year)
                .Distinct()
                .ToList();
        }
    }

    public int NumberOfRecords
    {
        get { return DataRecords.Count(); }
    }

    public int NumberOfMissingValues
    {
        get { return DataRecords.Count(x => x.Value == null); }
    }

    public double? Mean
    {
        get
        {
            if (mean == null)
            {
                mean = DataRecords.Average(x => x.Value);
                if (mean != null)
                {
                    mean = Math.Round(mean.Value, 4);
                }
            }

            return mean;
        }
    }

    public DateTimeOffset? RetrievedDate { get; set; }

    /// <summary>
    /// Identifies the content of the downloaded source files this was built from, so a cached copy can be checked
    /// against the current files. Null when unverified or when no source file is downloaded automatically.
    /// </summary>
    public string? SourceFingerprint { get; set; }

    public override string ToString()
    {
        return $"{DataType} | {DataAdjustment} | {BinGranularity} | {GeographicalEntity} | {DataRecords.Count()}";
    }
}
