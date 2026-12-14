using ClimateExplorer.Core.Model;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;

namespace ClimateExplorer.Core.UnitTests;

[TestClass]
public class LocationTitleTests
{
    [TestMethod]
    public void FullTitle_WithStationName_PutsCityInBracketsAfterStation()
    {
        var location = CreateLocation("Geelong", "Avalon Airport");

        Assert.AreEqual("Avalon Airport (Geelong), Australia", location.FullTitle);
    }

    [TestMethod]
    [DataRow("Surat", "Surat", "Surat, Australia")]
    [DataRow("Surat", "SURAT", "SURAT, Australia")]
    [DataRow("Dubai", "Dubai Intl", "Dubai Intl, Australia")]
    [DataRow("Waukegan", "Chicago Waukegan Rgnl AP", "Chicago Waukegan Rgnl AP, Australia")]
    [DataRow("San-Pedro", "San-Pedro AP", "San-Pedro AP, Australia")]
    public void FullTitle_StationNameHoldsName_LeavesBracketsOut(string name, string stationName, string expected)
    {
        var location = CreateLocation(name, stationName);

        Assert.AreEqual(expected, location.FullTitle);
    }

    [TestMethod]
    public void FullTitle_StationNameHoldsNameOnlyAsPartOfAWord_KeepsBrackets()
    {
        var location = CreateLocation("Sale", "Salem");

        Assert.AreEqual("Salem (Sale), Australia", location.FullTitle);
    }

    [TestMethod]
    public void FullTitle_WithoutStationName_IsNameAndCountry()
    {
        var location = CreateLocation("Laverton", null);

        Assert.AreEqual("Laverton, Australia", location.FullTitle);
    }

    [TestMethod]
    public void DisplayTitle_WithStationNameOverMaximumLength_UsesCountryCode()
    {
        // "Avalon Airport (Geelong), Australia" is 35 characters, over the 30 allowed.
        var location = CreateLocation("Geelong", "Avalon Airport");

        Assert.AreEqual("Avalon Airport (Geelong), AU", location.DisplayTitle);
    }

    [TestMethod]
    public void DisplayTitle_WithShortStationName_UsesCountryName()
    {
        var location = CreateLocation("Ayr", "Home Hill");

        Assert.AreEqual("Home Hill (Ayr), Australia", location.DisplayTitle);
    }

    [TestMethod]
    public void CodeTitle_WithStationName_IsStationAndCountryCode()
    {
        var location = CreateLocation("Geelong", "Avalon Airport");

        Assert.AreEqual("Avalon Airport, AU", location.CodeTitle);
    }

    [TestMethod]
    public void CodeTitle_WithoutStationName_IsNameAndCountryCode()
    {
        var location = CreateLocation("Laverton", null);

        Assert.AreEqual("Laverton, AU", location.CodeTitle);
    }

    [TestMethod]
    public void DisplayName_WithStationName_IsStation()
    {
        var location = CreateLocation("Geelong", "Avalon Airport");

        Assert.AreEqual("Avalon Airport", location.DisplayName);
    }

    [TestMethod]
    public void DisplayName_WithoutStationName_IsName()
    {
        var location = CreateLocation("Laverton", null);

        Assert.AreEqual("Laverton", location.DisplayName);
    }

    [TestMethod]
    public void DisplayName_Serialized_IsLeftOut()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(CreateLocation("Geelong", "Avalon Airport"));

        Assert.DoesNotContain("DisplayName", json);
    }

    [TestMethod]
    public void UrlReadyName_WithStationName_UsesTheNameOnly()
    {
        var location = CreateLocation("Geelong", "Avalon Airport");

        Assert.AreEqual("geelong", location.UrlReadyName());
    }

    [TestMethod]
    public void ToDisplayName_UpperCaseWithUnderscores_ReturnsTitleCaseWithSpaces()
    {
        Assert.AreEqual("Avalon Airport", Station.ToDisplayName("AVALON_AIRPORT"));
    }

    [TestMethod]
    public void ToDisplayName_AlreadyMixedCase_KeepsCase()
    {
        Assert.AreEqual("Station One", Station.ToDisplayName("Station One"));
    }

    [TestMethod]
    [DataRow("BELLAMBI_AWS", "Bellambi AWS")]
    [DataRow("ATLANTA_PEACHTREE_AP", "Atlanta Peachtree AP")]
    [DataRow("NEW_YORK_JFK_INTL_AP", "New York JFK Intl AP")]
    [DataRow("WILLIAMTOWN RAAF", "Williamtown RAAF")]
    [DataRow("SULTAN_MAHMUD_BADARUDDIN_II", "Sultan Mahmud Badaruddin II")]
    [DataRow("PORT MACQUARIE AIRPORT AWS (COMPARISON)", "Port Macquarie Airport AWS (Comparison)")]
    public void ToDisplayName_Abbreviation_KeepsCapitals(string name, string expected)
    {
        Assert.AreEqual(expected, Station.ToDisplayName(name));
    }

    [TestMethod]
    [DataRow("DALLAS_7_NE", "Dallas 7 NE")]
    [DataRow("TROY_3N", "Troy 3N")]
    [DataRow("BATTLE_CREEK_5NW", "Battle Creek 5NW")]
    public void ToDisplayName_CompassOffset_KeepsCapitals(string name, string expected)
    {
        Assert.AreEqual(expected, Station.ToDisplayName(name));
    }

    [TestMethod]
    [DataRow("MCKINLEY_PARK", "McKinley Park")]
    [DataRow("O'NEILL", "O'Neill")]
    [DataRow("M'SILA", "M'Sila")]
    [DataRow("KING'S_PARK", "King's Park")]
    [DataRow("CALGARY_INT'L_CS", "Calgary Int'l CS")]
    public void ToDisplayName_McOrApostrophe_CapitalisesAfterPrefix(string name, string expected)
    {
        Assert.AreEqual(expected, Station.ToDisplayName(name));
    }

    [TestMethod]
    [DataRow("ECHUCAAERODROME", "ECHUCA  AERODROME", "ECHUCA_AERODROME")]
    [DataRow("JOPLIN_REGIONALAIRPORT", "JOPLIN REGIONAL AIRPORT", "JOPLIN_REGIONAL_AIRPORT")]
    [DataRow("CAPT_JOSE_AQUINONES_GONZALE", "CAPT JOSE A QUINONES GONZALE", "CAPT_JOSE_A_QUINONES_GONZALE")]
    public void RestoreWordBreaks_ReferenceHasMoreBreaks_TakesThem(string name, string reference, string expected)
    {
        Assert.AreEqual(expected, Station.RestoreWordBreaks(name, reference));
    }

    [TestMethod]
    [DataRow("PAINTER_2W", "PAINTER 2 W")]
    [DataRow("PINE_VIEW_DAM", "PINEVIEW DAM")]
    [DataRow("MILAN_1_NW", "MILAN 1NW")]
    [DataRow("AVALON_AIRPORT", "AVALON AIRPORT")]
    [DataRow("ECHUCAAERODROME", "ECHUCA AIRPORT")]
    [DataRow("ECHUCAAERODROME", null)]
    [DataRow("PINEVIEW_DAM", "PINE VIEW RESERVOIR")]
    public void RestoreWordBreaks_ReferenceDoesNotOnlyAddBreaksBetweenLetters_KeepsName(string name, string? reference)
    {
        Assert.AreEqual(name, Station.RestoreWordBreaks(name, reference));
    }

    [TestMethod]
    public void RestoreWordBreaks_ThenToDisplayName_ReadsAsWords()
    {
        Assert.AreEqual("Echuca Aerodrome", Station.ToDisplayName(Station.RestoreWordBreaks("ECHUCAAERODROME", "ECHUCA AERODROME")));
    }

    [TestMethod]
    [DataRow("MACAPA", "Macapa")]
    [DataRow("SAN PEDRO", "San Pedro")]
    public void ToDisplayName_OrdinaryWord_TitleCase(string name, string expected)
    {
        Assert.AreEqual(expected, Station.ToDisplayName(name));
    }

    private static Location CreateLocation(string name, string? stationName)
    {
        return new Location
        {
            Id = Guid.NewGuid(),
            Name = name,
            StationName = stationName,
            CountryCode = "AU",
            Country = "Australia",
            Coordinates = new Coordinates(-38, 144),
        };
    }
}
