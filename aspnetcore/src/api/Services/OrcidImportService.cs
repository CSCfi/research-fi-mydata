using System;
using System.Collections.Generic;
using System.Data.SqlTypes;
using System.Linq;
using System.Threading.Tasks;
using api.Models.Log;
using api.Models.Orcid;
using api.Models.Ttv;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Constants = api.Models.Common.Constants;

namespace api.Services
{
    /*
     * OrcidImportService imports ORCID data into user profile.
     */
    public class OrcidImportService : IOrcidImportService
    {
        private readonly TtvContext _ttvContext;
        private readonly IUserProfileService _userProfileService;
        private readonly IOrcidApiService _orcidApiService;
        private readonly IOrcidJsonParserService _orcidJsonParserService;
        private readonly IOrganizationHandlerService _organizationHandlerService;
        private readonly IDataSourceHelperService _dataSourceHelperService;
        private readonly IUtilityService _utilityService;
        private readonly ILogger<OrcidImportService> _logger;

        // Maximum number of ORCID works (publications or datasets) loaded and saved at once.
        public int WorksBatchSize { get; set; } = 500;

        public OrcidImportService(
            TtvContext ttvContext, IUserProfileService userProfileService, IOrcidApiService orcidApiService, IOrcidJsonParserService orcidJsonParserService,
            IOrganizationHandlerService organizationHandlerService, IUtilityService utilityService, IDataSourceHelperService dataSourceHelperService, ILogger<OrcidImportService> logger)
        {
            _ttvContext = ttvContext;
            _userProfileService = userProfileService;
            _orcidApiService = orcidApiService;
            _orcidJsonParserService = orcidJsonParserService;
            _organizationHandlerService = organizationHandlerService;
            _utilityService = utilityService;
            _dataSourceHelperService = dataSourceHelperService;
            _logger = logger;
        }


        /*
         *  Add DimDates entities needed in ORCID record.
         *
         * For performance improvements, Entity Framework change tracker is disabled when adding new entities in foreach loop.
         *    _ttvContext.ChangeTracker.AutoDetectChangesEnabled = false;
         */
        public async Task AddDimDates(string orcidRecordJson, DateTime currentDateTime, LogUserIdentification logUserIdentification, OrcidImportStatistics statistics = null)
        {
            // Education DimDates
            List<OrcidEducation> educations = new();
            try
            {
                educations = _orcidJsonParserService.GetEducations(orcidRecordJson);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.ORCID_RECORD_PARSE,
                        state: LogContent.ActionState.IN_PROGRESS,
                        error: true,
                        message: ex.ToString()));
            }
            _ttvContext.ChangeTracker.AutoDetectChangesEnabled = false;
            foreach (OrcidEducation education in educations)
            {
                    // Start date
                    DimDate educationStartDate =
                        await _ttvContext.DimDates.FirstOrDefaultAsync(
                            dd => dd.Year == education.StartDate.Year &&
                            dd.Month == education.StartDate.Month &&
                            dd.Day == education.StartDate.Day);
                    if (educationStartDate == null)
                    {
                        educationStartDate = new DimDate()
                        {
                            Year = education.StartDate.Year,
                            Month = education.StartDate.Month,
                            Day = education.StartDate.Day,
                            SourceId = Constants.SourceIdentifiers.PROFILE_API,
                            SourceDescription = Constants.SourceDescriptions.PROFILE_API,
                            Created = currentDateTime,
                            Modified = currentDateTime
                        };
                        _ttvContext.DimDates.Add(educationStartDate);
                    }
                    // End date
                    DimDate educationEndDate =
                        await _ttvContext.DimDates.FirstOrDefaultAsync(
                            ed => ed.Year == education.EndDate.Year &&
                            ed.Month == education.EndDate.Month &&
                            ed.Day == education.EndDate.Day);
                    if (educationEndDate == null)
                    {
                        educationEndDate = new DimDate()
                        {
                            Year = education.EndDate.Year,
                            Month = education.EndDate.Month,
                            Day = education.EndDate.Day,
                            SourceId = Constants.SourceIdentifiers.PROFILE_API,
                            SourceDescription = Constants.SourceDescriptions.PROFILE_API,
                            Created = currentDateTime,
                            Modified = currentDateTime
                        };
                        _ttvContext.DimDates.Add(educationEndDate);
                    }
            }

            // Employment DimDates
            List<OrcidEmployment> employments = new();
            try
            {
                employments = _orcidJsonParserService.GetEmployments(orcidRecordJson);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.ORCID_RECORD_PARSE,
                        state: LogContent.ActionState.IN_PROGRESS,
                        error: true,
                        message: ex.ToString()));
            }
            foreach (OrcidEmployment employment in employments)
            {
                    // Start date
                    DimDate employmentStartDate =
                        await _ttvContext.DimDates.FirstOrDefaultAsync(
                            dd => dd.Year == employment.StartDate.Year &&
                            dd.Month == employment.StartDate.Month &&
                            dd.Day == employment.StartDate.Day);
                    if (employmentStartDate == null)
                    {
                        employmentStartDate = new DimDate()
                        {
                            Year = employment.StartDate.Year,
                            Month = employment.StartDate.Month,
                            Day = employment.StartDate.Day,
                            SourceId = Constants.SourceIdentifiers.PROFILE_API,
                            SourceDescription = Constants.SourceDescriptions.PROFILE_API,
                            Created = currentDateTime,
                            Modified = currentDateTime
                        };
                        _ttvContext.DimDates.Add(employmentStartDate);
                    }
                    // End date
                    DimDate employmentEndDate = await _ttvContext.DimDates.FirstOrDefaultAsync(
                        dd => dd.Year == employment.EndDate.Year &&
                        dd.Month == employment.EndDate.Month &&
                        dd.Day == employment.EndDate.Day);
                    if (employmentEndDate == null)
                    {
                        employmentEndDate = new DimDate()
                        {
                            Year = employment.EndDate.Year,
                            Month = employment.EndDate.Month,
                            Day = employment.EndDate.Day,
                            SourceId = Constants.SourceIdentifiers.PROFILE_API,
                            SourceDescription = Constants.SourceDescriptions.PROFILE_API,
                            Created = currentDateTime,
                            Modified = currentDateTime
                        };
                        _ttvContext.DimDates.Add(employmentEndDate);
                    }
            }

            // Funding DimDates
            List<OrcidFunding> fundings = new();
            try
            {
                fundings = _orcidJsonParserService.GetFundings(orcidRecordJson);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.ORCID_RECORD_PARSE,
                        state: LogContent.ActionState.IN_PROGRESS,
                        error: true,
                        message: ex.ToString()));
            }
            foreach (OrcidFunding funding in fundings)
            {
                    // Start data
                    DimDate fundingStartDate =
                        await _ttvContext.DimDates.FirstOrDefaultAsync(
                            dd => dd.Year == funding.StartDate.Year &&
                            dd.Month == funding.StartDate.Month &&
                            dd.Day == funding.StartDate.Day);
                    if (fundingStartDate == null)
                    {
                        fundingStartDate = new DimDate()
                        {
                            Year = funding.StartDate.Year,
                            Month = funding.StartDate.Month,
                            Day = funding.StartDate.Day,
                            SourceId = Constants.SourceIdentifiers.PROFILE_API,
                            SourceDescription = Constants.SourceDescriptions.PROFILE_API,
                            Created = currentDateTime,
                            Modified = currentDateTime
                        };
                        _ttvContext.DimDates.Add(fundingStartDate);
                    }
                    // End date
                    DimDate fundingEndDate = await _ttvContext.DimDates.FirstOrDefaultAsync(
                        dd => dd.Year == funding.EndDate.Year &&
                        dd.Month == funding.EndDate.Month &&
                        dd.Day == funding.EndDate.Day);
                    if (fundingEndDate == null)
                    {
                        fundingEndDate = new DimDate()
                        {
                            Year = funding.EndDate.Year,
                            Month = funding.EndDate.Month,
                            Day = funding.EndDate.Day,
                            SourceId = Constants.SourceIdentifiers.PROFILE_API,
                            SourceDescription = Constants.SourceDescriptions.PROFILE_API,
                            Created = currentDateTime,
                            Modified = currentDateTime
                        };
                        _ttvContext.DimDates.Add(fundingEndDate);
                    }
            }

            // Research activity DimDates
            List <OrcidResearchActivity> orcidResearchActivity_invitedPositionsAndDistinctionsMembershipsServices = new();
            try
            {
                orcidResearchActivity_invitedPositionsAndDistinctionsMembershipsServices = _orcidJsonParserService.GetProfileOnlyResearchActivityItems(orcidRecordJson);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.ORCID_RECORD_PARSE,
                        state: LogContent.ActionState.IN_PROGRESS,
                        error: true,
                        message: ex.ToString()));
            }
            List<OrcidResearchActivity> orcidResearchActivity_works = new();
            try
            {
                orcidResearchActivity_works = _orcidJsonParserService.GetWorks(orcidRecordJson, processOnlyResearchActivities: true).ResearchActivities;
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.ORCID_RECORD_PARSE,
                        state: LogContent.ActionState.IN_PROGRESS,
                        error: true,
                        message: ex.ToString()));
            }
            foreach (OrcidResearchActivity researchActivity in orcidResearchActivity_invitedPositionsAndDistinctionsMembershipsServices.Concat(orcidResearchActivity_works))
            {
                    // Start date
                    DimDate researchActivityStartDate =
                        await _ttvContext.DimDates.FirstOrDefaultAsync(
                            dd => dd.Year == researchActivity.StartDate.Year &&
                            dd.Month == researchActivity.StartDate.Month &&
                            dd.Day == researchActivity.StartDate.Day);
                    if (researchActivityStartDate == null)
                    {
                        researchActivityStartDate = new DimDate()
                        {
                            Year = researchActivity.StartDate.Year,
                            Month = researchActivity.StartDate.Month,
                            Day = researchActivity.StartDate.Day,
                            SourceId = Constants.SourceIdentifiers.PROFILE_API,
                            SourceDescription = Constants.SourceDescriptions.PROFILE_API,
                            Created = currentDateTime,
                            Modified = currentDateTime
                        };
                        _ttvContext.DimDates.Add(researchActivityStartDate);
                    }
                    // End date
                    DimDate researchActivityEndDate =
                        await _ttvContext.DimDates.FirstOrDefaultAsync(
                            dd => dd.Year == researchActivity.EndDate.Year &&
                            dd.Month == researchActivity.EndDate.Month &&
                            dd.Day == researchActivity.EndDate.Day);
                    if (researchActivityEndDate == null)
                    {
                        researchActivityEndDate = new DimDate()
                        {
                            Year = researchActivity.EndDate.Year,
                            Month = researchActivity.EndDate.Month,
                            Day = researchActivity.EndDate.Day,
                            SourceId = Constants.SourceIdentifiers.PROFILE_API,
                            SourceDescription = Constants.SourceDescriptions.PROFILE_API,
                            Created = currentDateTime,
                            Modified = currentDateTime
                        };
                        _ttvContext.DimDates.Add(researchActivityEndDate);
                    }
            }
            _ttvContext.ChangeTracker.AutoDetectChangesEnabled = true;
            statistics?.CaptureChanges(_ttvContext, countItems: false);
            await _ttvContext.SaveChangesAsync();
        }

        private static string Truncate(string value, int maxLength)
        {
            return value != null && value.Length > maxLength ? value.Substring(0, maxLength) : value;
        }

        // dim_web_link.url is nvarchar(511)
        private static string TruncateUrl(string url)
        {
            return Truncate(url, 511);
        }

        private static void SetOrcidTimestamps(
            FactFieldValue factFieldValue,
            DateTime? createdDate,
            DateTime? lastModifiedDate,
            DateTime currentDateTime,
            bool isNew = false)
        {
            factFieldValue.Created = createdDate ?? (isNew ? currentDateTime : factFieldValue.Created ?? currentDateTime);
            factFieldValue.Modified = lastModifiedDate ?? (isNew ? createdDate ?? currentDateTime : currentDateTime);
        }

        private static bool IsOrcidTimestampUnchanged(FactFieldValue factFieldValue, DateTime? lastModifiedDate)
        {
            return IsOrcidTimestampUnchanged(factFieldValue.Modified, lastModifiedDate);
        }

        private static bool IsOrcidTimestampUnchanged(DateTime? storedModified, DateTime? lastModifiedDate)
        {
            return lastModifiedDate.HasValue &&
                storedModified.HasValue &&
                TryGetSqlDateTimeValue(lastModifiedDate.Value, out DateTime incomingSqlDateTime) &&
                TryGetSqlDateTimeValue(storedModified.Value, out DateTime storedSqlDateTime) &&
                incomingSqlDateTime <= storedSqlDateTime;
        }

        private static bool TryGetSqlDateTimeValue(DateTime value, out DateTime sqlDateTimeValue)
        {
            try
            {
                sqlDateTimeValue = new SqlDateTime(value).Value;
                return true;
            }
            catch (SqlTypeException)
            {
                sqlDateTimeValue = default;
                return false;
            }
        }

        /*
         * Helper method, add DimWebLink
         */
        private DimWebLink GetDimWebLink(
            string url,
            DateTime currentDateTime,
            string label=null,
            DimKnownPerson dimKnownPerson=null,
            DimProfileOnlyDataset dimProfileOnlyDataset=null,
            DimProfileOnlyFundingDecision dimProfileOnlyFundingDecision=null,
            DimProfileOnlyResearchActivity dimProfileOnlyResearchActivity=null
        )
        {
            return new DimWebLink()
            {
                Url = TruncateUrl(url),
                LinkLabel = Truncate(label, 255),
                DimKnownPerson = dimKnownPerson,
                DimProfileOnlyDataset = dimProfileOnlyDataset,
                DimProfileOnlyFundingDecision = dimProfileOnlyFundingDecision,
                DimProfileOnlyResearchActivity = dimProfileOnlyResearchActivity,
                SourceId = Constants.SourceIdentifiers.PROFILE_API,
                SourceDescription = Constants.SourceDescriptions.PROFILE_API,
                Created = currentDateTime,
                Modified = currentDateTime
            };
        }



        /*
         * Import ORCID record json into user profile.
         *
         * The ORCID record is fetched once by the caller, but it is imported in sections to keep
         * each database load and save small enough for very large ORCID records:
         *   1. "person" (names, biography, researcher urls, emails, keywords, external identifiers)
         *   2. "activities-summary" except works (educations, employments, fundings, research activities)
         *   3. works (publications and datasets), in batches. See ImportOrcidWorksSection.
         * Each section loads only its own ORCID facts, reconciles and removes them, and saves its changes.
         * The change tracker is cleared between sections. The sections are committed separately, so if a later
         * section fails, the earlier sections stay imported and the next import reconciles the rest.
         *
         * For performance improvements, Entity Framework change tracker is disabled when adding new entities in foreach loop.
         *    _ttvContext.ChangeTracker.AutoDetectChangesEnabled = false;
         */
        public async Task<OrcidImportStatistics> ImportOrcidRecordJsonIntoUserProfile(int userprofileId, string orcidRecordJson, LogUserIdentification logUserIdentification)
        {
            OrcidImportStatistics statistics = new();
            DateTime currentDateTime = _utilityService.GetCurrentDateTime();
            int orcidRegisteredDataSourceId = _dataSourceHelperService.DimRegisteredDataSourceId_ORCID;

            await ImportOrcidPersonSection(userprofileId, orcidRecordJson, orcidRegisteredDataSourceId, currentDateTime, logUserIdentification, statistics);
            _ttvContext.ChangeTracker.Clear(); // Detach profile section entities before loading activities

            // DimDates are needed only by activities.
            await AddDimDates(orcidRecordJson, currentDateTime, logUserIdentification, statistics);
            _ttvContext.ChangeTracker.Clear(); // Detach tracked DimDate entities to free memory

            OrcidWorks orcidWorks = new();
            try
            {
                orcidWorks = _orcidJsonParserService.GetWorks(orcidRecordJson);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.ORCID_RECORD_PARSE,
                        state: LogContent.ActionState.IN_PROGRESS,
                        error: true,
                        message: ex.ToString()));
            }

            await ImportOrcidActivitiesSection(userprofileId, orcidRecordJson, orcidWorks.ResearchActivities, orcidRegisteredDataSourceId, currentDateTime, logUserIdentification, statistics);
            _ttvContext.ChangeTracker.Clear(); // Detach activities section entities before importing works

            await ImportOrcidWorksSection(userprofileId, orcidWorks, orcidRegisteredDataSourceId, currentDateTime, logUserIdentification, statistics);

            return statistics;
        }

        /*
         * Load user profile with ORCID facts of the "person" section only.
         */
        private Task<DimUserProfile> GetUserProfileWithOrcidPersonData(int userprofileId, int orcidRegisteredDataSourceId)
        {
            string queryTag = $"Insert ORCID person data, dim_user_profile.id={userprofileId}";
            return _ttvContext.DimUserProfiles.TagWith(queryTag).Where(dup => dup.Id == userprofileId)
                .Include(dup => dup.DimFieldDisplaySettings)
                .Include(dup => dup.DimKnownPerson)
                .Include(dup => dup.FactFieldValues.Where(ffv => ffv.DimRegisteredDataSourceId == orcidRegisteredDataSourceId &&
                    (ffv.DimNameId > 0 || ffv.DimWebLinkId > 0 || ffv.DimResearcherDescriptionId > 0 ||
                     ffv.DimEmailAddrressId > 0 || ffv.DimKeywordId > 0 || ffv.DimPidId > 0)))
                    .ThenInclude(ffv => ffv.DimName)
                .Include(dup => dup.FactFieldValues)
                    .ThenInclude(ffv => ffv.DimWebLink)
                .Include(dup => dup.FactFieldValues)
                    .ThenInclude(ffv => ffv.DimResearcherDescription)
                .Include(dup => dup.FactFieldValues)
                    .ThenInclude(ffv => ffv.DimEmailAddrress)
                .Include(dup => dup.FactFieldValues)
                    .ThenInclude(ffv => ffv.DimKeyword)
                .Include(dup => dup.FactFieldValues)
                    .ThenInclude(ffv => ffv.DimPid)
                .Include(dup => dup.FactFieldValues)
                    .ThenInclude(ffv => ffv.DimPidIdOrcidPutCodeNavigation)
                .FirstOrDefaultAsync();
        }

        /*
         * Load user profile with ORCID facts of the "activities-summary" section, excluding works
         * (publications and datasets), which are imported in batches by ImportOrcidWorksSection.
         */
        private Task<DimUserProfile> GetUserProfileWithOrcidActivityData(int userprofileId, int orcidRegisteredDataSourceId)
        {
            string queryTag = $"Insert ORCID activities data, dim_user_profile.id={userprofileId}";
            return _ttvContext.DimUserProfiles.TagWith(queryTag).Where(dup => dup.Id == userprofileId)
                .Include(dup => dup.DimFieldDisplaySettings)
                .Include(dup => dup.DimKnownPerson)
                .Include(dup => dup.FactFieldValues.Where(ffv => ffv.DimRegisteredDataSourceId == orcidRegisteredDataSourceId &&
                    (ffv.DimEducationId > 0 || ffv.DimAffiliationId > 0 ||
                     ffv.DimProfileOnlyResearchActivityId > 0 || ffv.DimProfileOnlyFundingDecisionId > 0)))
                    .ThenInclude(ffv => ffv.DimPidIdOrcidPutCodeNavigation)
                .Include(dup => dup.FactFieldValues)
                    .ThenInclude(ffv => ffv.DimEducation)
                        .ThenInclude(de => de.DimStartDateNavigation)
                .Include(dup => dup.FactFieldValues)
                    .ThenInclude(ffv => ffv.DimEducation)
                        .ThenInclude(de => de.DimEndDateNavigation)
                .Include(dup => dup.FactFieldValues)
                    .ThenInclude(ffv => ffv.DimAffiliation)
                        .ThenInclude(da => da.StartDateNavigation)
                .Include(dup => dup.FactFieldValues)
                    .ThenInclude(ffv => ffv.DimAffiliation)
                        .ThenInclude(da => da.EndDateNavigation)
                .Include(dup => dup.FactFieldValues)
                    .ThenInclude(ffv => ffv.DimProfileOnlyResearchActivity)
                        .ThenInclude(ra => ra.DimWebLinks)
                .Include(dup => dup.FactFieldValues)
                    .ThenInclude(ffv => ffv.DimProfileOnlyFundingDecision)
                        .ThenInclude(fd => fd.DimWebLinks)
                .Include(dup => dup.FactFieldValues)
                    .ThenInclude(ffv => ffv.DimIdentifierlessData)
                        .ThenInclude(did => did.InverseDimIdentifierlessData) // DimIdentifierlessData can have a child entity.
                .FirstOrDefaultAsync();
        }

        /*
         * Import ORCID "person" section into user profile and save.
         */
        private async Task ImportOrcidPersonSection(
            int userprofileId,
            string orcidRecordJson,
            int orcidRegisteredDataSourceId,
            DateTime currentDateTime,
            LogUserIdentification logUserIdentification,
            OrcidImportStatistics statistics)
        {
            DimUserProfile dimUserProfile = await GetUserProfileWithOrcidPersonData(userprofileId, orcidRegisteredDataSourceId);

            // Helper object to store processed IDs, used when deciding what data needs to be removed.
            OrcidImportHelper orcidImportHelper = new();



            // Name
            DimFieldDisplaySetting dimFieldDisplaySettingsName =
                dimUserProfile.DimFieldDisplaySettings.FirstOrDefault(dimFieldDisplaysettingsName => dimFieldDisplaysettingsName.FieldIdentifier == Constants.FieldIdentifiers.PERSON_NAME);
            // FactFieldValues
            FactFieldValue factFieldValuesName =
                dimUserProfile.FactFieldValues.FirstOrDefault(
                    ffv => ffv.DimFieldDisplaySettings.Id == dimFieldDisplaySettingsName.Id && ffv.DimRegisteredDataSourceId == orcidRegisteredDataSourceId);
            OrcidName orcidName = _orcidJsonParserService.GetName(orcidRecordJson);
            if (factFieldValuesName != null)
            {
                // Mark as processed
                orcidImportHelper.dimNameIds.Add(factFieldValuesName.DimName.Id);

                if (!IsOrcidTimestampUnchanged(factFieldValuesName, orcidName.LastModifiedDate))
                {
                    // Update existing DimName
                    DimName dimName = factFieldValuesName.DimName;
                    dimName.LastName = Truncate(orcidName.FamilyName, 255);
                    dimName.FirstNames = Truncate(orcidName.GivenNames, 255);
                    dimName.Modified = currentDateTime;
                    // Update existing FactFieldValue
                    SetOrcidTimestamps(factFieldValuesName, orcidName.CreatedDate, orcidName.LastModifiedDate, currentDateTime);
                }
            }
            else
            {
                // Create new DimName
                DimName dimName = new()
                {
                    LastName = Truncate(orcidName.FamilyName, 255),
                    FirstNames = Truncate(orcidName.GivenNames, 255),
                    DimKnownPersonIdConfirmedIdentity = dimUserProfile.DimKnownPersonId,
                    DimRegisteredDataSourceId = orcidRegisteredDataSourceId,
                    SourceId = Constants.SourceIdentifiers.PROFILE_API,
                    SourceDescription = Constants.SourceDescriptions.PROFILE_API,
                    Created = currentDateTime,
                    Modified = currentDateTime
                };
                _ttvContext.DimNames.Add(dimName);
                // Create FactFieldValues for name
                factFieldValuesName = _userProfileService.GetEmptyFactFieldValue();
                factFieldValuesName.DimUserProfile = dimUserProfile;
                factFieldValuesName.DimFieldDisplaySettings = dimFieldDisplaySettingsName;
                factFieldValuesName.DimRegisteredDataSourceId = orcidRegisteredDataSourceId;
                factFieldValuesName.DimName = dimName;
                SetOrcidTimestamps(factFieldValuesName, orcidName.CreatedDate, orcidName.LastModifiedDate, currentDateTime, isNew: true);
                factFieldValuesName.Show = true; // ORCID name is selected by default.
                _ttvContext.FactFieldValues.Add(factFieldValuesName);
            }
            statistics.TrackItem(factFieldValuesName);



            // Other names
            List<OrcidOtherName> otherNames = new();
            try
            {
                otherNames = _orcidJsonParserService.GetOtherNames(orcidRecordJson);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.ORCID_RECORD_PARSE,
                        state: LogContent.ActionState.IN_PROGRESS,
                        error: true,
                        message: ex.ToString()));
            }
            // Get DimFieldDisplaySettings for other name
            DimFieldDisplaySetting dimFieldDisplaySettingsOtherName =
                dimUserProfile.DimFieldDisplaySettings.FirstOrDefault(dfdsOtherName => dfdsOtherName.FieldIdentifier == Constants.FieldIdentifiers.PERSON_OTHER_NAMES);
            Dictionary<int, int> otherNamePutCodeCounts = otherNames
                .Where(otherName => otherName.PutCode?.Value.HasValue == true)
                .GroupBy(otherName => otherName.PutCode.Value.Value)
                .ToDictionary(group => group.Key, group => group.Count());
            _ttvContext.ChangeTracker.AutoDetectChangesEnabled = false;
            foreach (OrcidOtherName otherName in otherNames)
            {
                int? putCode = otherName.PutCode?.Value;
                List<FactFieldValue> matchingOtherNameFactFieldValues = putCode.HasValue
                    ? dimUserProfile.FactFieldValues.Where(ffv =>
                        ffv.DimFieldDisplaySettings == dimFieldDisplaySettingsOtherName &&
                        ffv.DimPidIdOrcidPutCode > 0 &&
                        ffv.DimPidIdOrcidPutCodeNavigation.PidContent == putCode.Value.ToString()).ToList()
                    : new List<FactFieldValue>();
                FactFieldValue factFieldValuesOtherName = matchingOtherNameFactFieldValues.FirstOrDefault();

                if (factFieldValuesOtherName != null)
                {
                    bool hasUniquePutCodeMatch =
                        putCode.HasValue &&
                        otherNamePutCodeCounts[putCode.Value] == 1 &&
                        matchingOtherNameFactFieldValues.Count == 1;
                    if (hasUniquePutCodeMatch && IsOrcidTimestampUnchanged(factFieldValuesOtherName, otherName.LastModifiedDate))
                    {
                        orcidImportHelper.dimNameIds.Add(factFieldValuesOtherName.DimName.Id);
                        statistics.TrackItem(factFieldValuesOtherName);
                        continue;
                    }

                    // Update existing DimName
                    DimName dimName_otherName = factFieldValuesOtherName.DimName;
                    dimName_otherName.FullName = Truncate(otherName.Value, 255);
                    dimName_otherName.Modified = currentDateTime;
                    // Update existing FactFieldValue
                    SetOrcidTimestamps(factFieldValuesOtherName, otherName.CreatedDate, otherName.LastModifiedDate, currentDateTime);
                    // Mark as processed
                    orcidImportHelper.dimNameIds.Add(factFieldValuesOtherName.DimName.Id);
                }
                else
                {
                    // Create new DimName for other name
                    DimName dimName_otherName = new()
                    {
                        FullName = Truncate(otherName.Value, 255),
                        DimKnownPersonIdConfirmedIdentity = dimUserProfile.DimKnownPersonId,
                        DimRegisteredDataSourceId = orcidRegisteredDataSourceId,
                        SourceId = Constants.SourceIdentifiers.PROFILE_API,
                        SourceDescription = Constants.SourceDescriptions.PROFILE_API,
                        Created = currentDateTime,
                        Modified = currentDateTime
                    };
                    _ttvContext.DimNames.Add(dimName_otherName);

                    // Add other name ORCID put code into DimPid
                    DimPid dimPidOrcidPutCodeOtherName = _userProfileService.GetEmptyDimPid();
                    dimPidOrcidPutCodeOtherName.PidContent = otherName.PutCode.GetDbValue();
                    dimPidOrcidPutCodeOtherName.PidType = Constants.PidTypes.ORCID_PUT_CODE;
                    dimPidOrcidPutCodeOtherName.DimKnownPersonId = dimUserProfile.DimKnownPersonId;
                    dimPidOrcidPutCodeOtherName.SourceId = Constants.SourceIdentifiers.PROFILE_API;
                    _ttvContext.DimPids.Add(dimPidOrcidPutCodeOtherName);

                    // Create FactFieldValues for other name
                    factFieldValuesOtherName = _userProfileService.GetEmptyFactFieldValue();
                    factFieldValuesOtherName.DimUserProfile = dimUserProfile;
                    factFieldValuesOtherName.DimFieldDisplaySettings = dimFieldDisplaySettingsOtherName;
                    factFieldValuesOtherName.DimRegisteredDataSourceId = orcidRegisteredDataSourceId;
                    factFieldValuesOtherName.DimName = dimName_otherName;
                    factFieldValuesOtherName.DimPidIdOrcidPutCodeNavigation = dimPidOrcidPutCodeOtherName;
                    SetOrcidTimestamps(factFieldValuesOtherName, otherName.CreatedDate, otherName.LastModifiedDate, currentDateTime, isNew: true);
                    factFieldValuesOtherName.Show = _userProfileService.SetFactFieldValuesShow(dimUserProfile, Constants.FieldIdentifiers.PERSON_OTHER_NAMES, logUserIdentification);
                    _ttvContext.FactFieldValues.Add(factFieldValuesOtherName);
                }
                statistics.TrackItem(factFieldValuesOtherName);
            }
            _ttvContext.ChangeTracker.AutoDetectChangesEnabled = true;
            otherNames = null;



            // Researcher urls
            List<OrcidResearcherUrl> researcherUrls = new();
            try
            {
                researcherUrls = _orcidJsonParserService.GetResearcherUrls(orcidRecordJson);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.ORCID_RECORD_PARSE,
                        state: LogContent.ActionState.IN_PROGRESS,
                        error: true,
                        message: ex.ToString()));
            }
            // Get DimFieldDisplaySettings for weblink
            DimFieldDisplaySetting dimFieldDisplaySettingsWebLink =
                dimUserProfile.DimFieldDisplaySettings.FirstOrDefault(dfdsWebLink => dfdsWebLink.FieldIdentifier == Constants.FieldIdentifiers.PERSON_WEB_LINK);
            Dictionary<int, int> researcherUrlPutCodeCounts = researcherUrls
                .Where(researchUrl => researchUrl.PutCode?.Value.HasValue == true)
                .GroupBy(researchUrl => researchUrl.PutCode.Value.Value)
                .ToDictionary(group => group.Key, group => group.Count());
            _ttvContext.ChangeTracker.AutoDetectChangesEnabled = false;
            foreach (OrcidResearcherUrl researchUrl in researcherUrls)
            {
                int? putCode = researchUrl.PutCode?.Value;
                List<FactFieldValue> matchingResearcherUrlFactFieldValues = putCode.HasValue
                    ? dimUserProfile.FactFieldValues.Where(ffv =>
                        ffv.DimFieldDisplaySettings == dimFieldDisplaySettingsWebLink &&
                        ffv.DimPidIdOrcidPutCode > 0 &&
                        ffv.DimPidIdOrcidPutCodeNavigation.PidContent == putCode.Value.ToString()).ToList()
                    : new List<FactFieldValue>();
                FactFieldValue factFieldValuesWebLink = matchingResearcherUrlFactFieldValues.FirstOrDefault();

                if (factFieldValuesWebLink != null)
                {
                    bool hasUniquePutCodeMatch =
                        putCode.HasValue &&
                        researcherUrlPutCodeCounts[putCode.Value] == 1 &&
                        matchingResearcherUrlFactFieldValues.Count == 1;
                    if (hasUniquePutCodeMatch && IsOrcidTimestampUnchanged(factFieldValuesWebLink, researchUrl.LastModifiedDate))
                    {
                        orcidImportHelper.dimWebLinkIds.Add(factFieldValuesWebLink.DimWebLink.Id);
                        statistics.TrackItem(factFieldValuesWebLink);
                        continue;
                    }

                    // Update existing DimWebLink
                    DimWebLink dimWebLink = factFieldValuesWebLink.DimWebLink;
                    dimWebLink.Url = TruncateUrl(researchUrl.Url);
                    dimWebLink.LinkLabel = Truncate(researchUrl.UrlName, 255);
                    dimWebLink.Modified = currentDateTime;
                    // Update existing FactFieldValue
                    SetOrcidTimestamps(factFieldValuesWebLink, researchUrl.CreatedDate, researchUrl.LastModifiedDate, currentDateTime);
                    // Mark as processed
                    orcidImportHelper.dimWebLinkIds.Add(factFieldValuesWebLink.DimWebLink.Id);
                }
                else
                {
                    // Create new DimWebLink
                    DimWebLink dimWebLink = GetDimWebLink(
                        url: researchUrl.Url,
                        label: researchUrl.UrlName,
                        currentDateTime: currentDateTime,
                        dimKnownPerson: dimUserProfile.DimKnownPerson);
                    _ttvContext.DimWebLinks.Add(dimWebLink);

                    // Add web link ORCID put code into DimPid
                    DimPid dimPidOrcidPutCodeWebLink = _userProfileService.GetEmptyDimPid();
                    dimPidOrcidPutCodeWebLink.PidContent = researchUrl.PutCode.GetDbValue();
                    dimPidOrcidPutCodeWebLink.PidType = Constants.PidTypes.ORCID_PUT_CODE;
                    dimPidOrcidPutCodeWebLink.DimKnownPersonId = dimUserProfile.DimKnownPersonId;
                    dimPidOrcidPutCodeWebLink.SourceId = Constants.SourceIdentifiers.PROFILE_API;
                    _ttvContext.DimPids.Add(dimPidOrcidPutCodeWebLink);

                    // Create FactFieldValues for weblink
                    factFieldValuesWebLink = _userProfileService.GetEmptyFactFieldValue();
                    factFieldValuesWebLink.DimUserProfile = dimUserProfile;
                    factFieldValuesWebLink.DimFieldDisplaySettings = dimFieldDisplaySettingsWebLink;
                    factFieldValuesWebLink.DimWebLink = dimWebLink;
                    factFieldValuesWebLink.DimRegisteredDataSourceId = orcidRegisteredDataSourceId;
                    factFieldValuesWebLink.DimPidIdOrcidPutCodeNavigation = dimPidOrcidPutCodeWebLink;
                    SetOrcidTimestamps(factFieldValuesWebLink, researchUrl.CreatedDate, researchUrl.LastModifiedDate, currentDateTime, isNew: true);
                    factFieldValuesWebLink.Show = _userProfileService.SetFactFieldValuesShow(dimUserProfile, Constants.FieldIdentifiers.PERSON_WEB_LINK, logUserIdentification);
                    _ttvContext.FactFieldValues.Add(factFieldValuesWebLink);
                }
                statistics.TrackItem(factFieldValuesWebLink);
            }
            _ttvContext.ChangeTracker.AutoDetectChangesEnabled = true;
            researcherUrls = null;



            // Researcher description
            OrcidBiography biography = null;
            try
            {
                biography = _orcidJsonParserService.GetBiography(orcidRecordJson);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.ORCID_RECORD_PARSE,
                        state: LogContent.ActionState.IN_PROGRESS,
                        error: true,
                        message: ex.ToString()));
            }
            // Get DimFieldDisplaySettings for researcher description
            DimFieldDisplaySetting dimFieldDisplaySettingsResearcherDescription =
                dimUserProfile.DimFieldDisplaySettings.FirstOrDefault(
                    dimFieldDisplaySettingsResearcherDescription => dimFieldDisplaySettingsResearcherDescription.FieldIdentifier == Constants.FieldIdentifiers.PERSON_RESEARCHER_DESCRIPTION);
            if (biography != null)
            {
                // Check if FactFieldValues contains entry pointing to DimResearcherDescriptions, which has ORCID as data source
                FactFieldValue factFieldValuesResearcherDescription =
                    dimUserProfile.FactFieldValues.FirstOrDefault(ffv =>
                        ffv.DimFieldDisplaySettings == dimFieldDisplaySettingsResearcherDescription &&
                        ffv.DimResearcherDescriptionId > 0 &&
                        ffv.DimRegisteredDataSourceId == orcidRegisteredDataSourceId);

                if (factFieldValuesResearcherDescription != null)
                {
                    // Mark as processed
                    orcidImportHelper.dimResearcherDescriptionIds.Add(factFieldValuesResearcherDescription.DimResearcherDescription.Id);

                    if (!IsOrcidTimestampUnchanged(factFieldValuesResearcherDescription, biography.LastModifiedDate))
                    {
                        // Update existing DimResearcherDescription
                        factFieldValuesResearcherDescription.DimResearcherDescription.ResearchDescriptionEn = biography.Value;
                        factFieldValuesResearcherDescription.DimResearcherDescription.Modified = currentDateTime;
                        // Update existing FactFieldValue
                        SetOrcidTimestamps(factFieldValuesResearcherDescription, biography.CreatedDate, biography.LastModifiedDate, currentDateTime);
                    }
                }
                else
                {   // Create new DimResearcherDescription
                    DimResearcherDescription dimResearcherDescription = new ()
                    {
                        ResearchDescriptionFi = "",
                        ResearchDescriptionEn = biography.Value,
                        ResearchDescriptionSv = "",
                        SourceId = Constants.SourceIdentifiers.PROFILE_API,
                        SourceDescription = Constants.SourceDescriptions.PROFILE_API,
                        Created = currentDateTime,
                        Modified = currentDateTime,
                        DimKnownPersonId = dimUserProfile.DimKnownPersonId,
                        DimRegisteredDataSourceId = orcidRegisteredDataSourceId
                    };
                    _ttvContext.DimResearcherDescriptions.Add(dimResearcherDescription);

                    // Create FactFieldValues for researcher description
                    factFieldValuesResearcherDescription = _userProfileService.GetEmptyFactFieldValue();
                    factFieldValuesResearcherDescription.DimUserProfile = dimUserProfile;
                    factFieldValuesResearcherDescription.DimFieldDisplaySettings = dimFieldDisplaySettingsResearcherDescription;
                    factFieldValuesResearcherDescription.DimResearcherDescription = dimResearcherDescription;
                    factFieldValuesResearcherDescription.DimRegisteredDataSourceId = orcidRegisteredDataSourceId;
                    SetOrcidTimestamps(factFieldValuesResearcherDescription, biography.CreatedDate, biography.LastModifiedDate, currentDateTime, isNew: true);
                    factFieldValuesResearcherDescription.Show = _userProfileService.SetFactFieldValuesShow(dimUserProfile, Constants.FieldIdentifiers.PERSON_RESEARCHER_DESCRIPTION, logUserIdentification);
                    _ttvContext.FactFieldValues.Add(factFieldValuesResearcherDescription);
                }
                statistics.TrackItem(factFieldValuesResearcherDescription);
            }
            biography = null;



            // Email
            List<OrcidEmail> emails = new();
            try
            {
                emails = _orcidJsonParserService.GetEmails(orcidRecordJson);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.ORCID_RECORD_PARSE,
                        state: LogContent.ActionState.IN_PROGRESS,
                        error: true,
                        message: ex.ToString()));
            }
            // Email: DimFieldDisplaySettings
            DimFieldDisplaySetting dimFieldDisplaySettingsEmailAddress =
                dimUserProfile.DimFieldDisplaySettings.FirstOrDefault(
                    dimFieldDisplaySettingsEmailAddress => dimFieldDisplaySettingsEmailAddress.FieldIdentifier == Constants.FieldIdentifiers.PERSON_EMAIL_ADDRESS);
            _ttvContext.ChangeTracker.AutoDetectChangesEnabled = false;
            foreach (OrcidEmail email in emails)
            {
                string emailValue = Truncate(email.Value, 255);

                List<FactFieldValue> matchingEmails =
                    dimUserProfile.FactFieldValues.Where(ffv =>
                        ffv.DimFieldDisplaySettings == dimFieldDisplaySettingsEmailAddress &&
                        ffv.DimEmailAddrressId > 0 &&
                        ffv.DimEmailAddrress.Email == emailValue).ToList();
                bool ambiguousEmail = string.IsNullOrEmpty(emailValue) ||
                    emails.Count(otherEmail => Truncate(otherEmail.Value, 255) == emailValue) > 1 ||
                    matchingEmails.Count > 1 ||
                    (matchingEmails.Count == 1 && email.Value != emailValue);

                if (ambiguousEmail)
                {
                    _logger.LogWarning(
                        "ORCID email import could not identify an email uniquely for user profile {UserProfileId}; timestamp metadata was not applied.",
                        userprofileId);
                    foreach (FactFieldValue match in matchingEmails)
                    {
                        orcidImportHelper.dimEmailAddressIds.Add(match.DimEmailAddrressId);
                    }
                    statistics.TrackFailedItem();
                    continue;
                }

                FactFieldValue factFieldValuesEmail = matchingEmails.FirstOrDefault();

                if (factFieldValuesEmail != null)
                {
                    orcidImportHelper.dimEmailAddressIds.Add(factFieldValuesEmail.DimEmailAddrressId);
                    if (!IsOrcidTimestampUnchanged(factFieldValuesEmail, email.LastModifiedDate))
                    {
                        SetOrcidTimestamps(factFieldValuesEmail, email.CreatedDate, email.LastModifiedDate, currentDateTime);
                    }
                }
                else
                {
                    // Create new DimEmailAddrress
                    DimEmailAddrress dimEmailAddress = new()
                    {
                        Email = emailValue,
                        SourceId = Constants.SourceIdentifiers.PROFILE_API,
                        SourceDescription = Constants.SourceDescriptions.PROFILE_API,
                        Created = currentDateTime,
                        Modified = currentDateTime,
                        DimKnownPersonId = dimUserProfile.DimKnownPersonId,
                        DimRegisteredDataSourceId = orcidRegisteredDataSourceId,
                        DimContactInformationId = -1
                    };
                    _ttvContext.DimEmailAddrresses.Add(dimEmailAddress);

                    // Email: FactFieldValues
                    factFieldValuesEmail = _userProfileService.GetEmptyFactFieldValue();
                    factFieldValuesEmail.DimUserProfile = dimUserProfile;
                    factFieldValuesEmail.DimFieldDisplaySettings = dimFieldDisplaySettingsEmailAddress;
                    factFieldValuesEmail.DimRegisteredDataSourceId = orcidRegisteredDataSourceId;
                    factFieldValuesEmail.DimEmailAddrress = dimEmailAddress;
                    SetOrcidTimestamps(factFieldValuesEmail, email.CreatedDate, email.LastModifiedDate, currentDateTime, isNew: true);

                    // Add email address ORCID put code into DimPid.
                    // In ORCID data the email has field put code, but it seems to be always null.
                    if (email.PutCode.Value != null)
                    {
                        DimPid dimPidOrcidPutCodeEmail = _userProfileService.GetEmptyDimPid();
                        dimPidOrcidPutCodeEmail.PidContent = email.PutCode.GetDbValue();
                        dimPidOrcidPutCodeEmail.PidType = Constants.PidTypes.ORCID_PUT_CODE;
                        dimPidOrcidPutCodeEmail.DimKnownPersonId = dimUserProfile.DimKnownPersonId;
                        dimPidOrcidPutCodeEmail.SourceId = Constants.SourceIdentifiers.PROFILE_API;
                        _ttvContext.DimPids.Add(dimPidOrcidPutCodeEmail);

                        factFieldValuesEmail.DimPidIdOrcidPutCodeNavigation = dimPidOrcidPutCodeEmail;
                    }
                    factFieldValuesEmail.Show = _userProfileService.SetFactFieldValuesShow(dimUserProfile, Constants.FieldIdentifiers.PERSON_EMAIL_ADDRESS, logUserIdentification);

                    _ttvContext.FactFieldValues.Add(factFieldValuesEmail);
                }
                statistics.TrackItem(factFieldValuesEmail);
            }
            _ttvContext.ChangeTracker.AutoDetectChangesEnabled = true;
            emails = null;



            // Keyword
            List<OrcidKeyword> keywords = new();
            try
            {
                keywords = _orcidJsonParserService.GetKeywords(orcidRecordJson);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.ORCID_RECORD_PARSE,
                        state: LogContent.ActionState.IN_PROGRESS,
                        error: true,
                        message: ex.ToString()));
            }
            // Get DimFieldDisplaySettings for keyword
            DimFieldDisplaySetting dimFieldDisplaySettingsKeyword =
                dimUserProfile.DimFieldDisplaySettings.FirstOrDefault(dfdsKeyword => dfdsKeyword.FieldIdentifier == Constants.FieldIdentifiers.PERSON_KEYWORD);
            _ttvContext.ChangeTracker.AutoDetectChangesEnabled = false;
            foreach (OrcidKeyword keyword in keywords)
            {
                // Check if FactFieldValues contains entry, which points to ORCID put code value in DimKeyword
                FactFieldValue factFieldValuesKeyword =
                    dimUserProfile.FactFieldValues.FirstOrDefault(ffv =>
                        ffv.DimFieldDisplaySettings == dimFieldDisplaySettingsKeyword &&
                        ffv.DimPidIdOrcidPutCode > 0 &&
                        ffv.DimPidIdOrcidPutCodeNavigation.PidContent == keyword.PutCode.Value.ToString());

                if (factFieldValuesKeyword != null)
                {
                    // Update existing DimKeyword
                    DimKeyword dimKeyword = factFieldValuesKeyword.DimKeyword;
                    dimKeyword.Keyword = Truncate(keyword.Value, 255);
                    dimKeyword.Modified = currentDateTime;
                    // Update existing FactFieldValue
                    SetOrcidTimestamps(factFieldValuesKeyword, keyword.CreatedDate, keyword.LastModifiedDate, currentDateTime);
                    // Mark as processed
                    orcidImportHelper.dimKeywordIds.Add(factFieldValuesKeyword.DimKeywordId);
                }
                else
                {
                    // Create new DimKeyword
                    DimKeyword dimKeyword = new()
                    {
                        Keyword = Truncate(keyword.Value, 255),
                        SourceId = Constants.SourceIdentifiers.PROFILE_API,
                        SourceDescription = Constants.SourceDescriptions.PROFILE_API,
                        DimRegisteredDataSourceId = orcidRegisteredDataSourceId,
                        Created = currentDateTime,
                        Modified = currentDateTime
                    };
                    _ttvContext.DimKeywords.Add(dimKeyword);

                    // Add keyword ORCID put code into DimPid
                    DimPid dimPidOrcidPutCodeKeyword = _userProfileService.GetEmptyDimPid();
                    dimPidOrcidPutCodeKeyword.PidContent = keyword.PutCode.GetDbValue();
                    dimPidOrcidPutCodeKeyword.PidType = Constants.PidTypes.ORCID_PUT_CODE;
                    dimPidOrcidPutCodeKeyword.DimKnownPersonId = dimUserProfile.DimKnownPersonId;
                    dimPidOrcidPutCodeKeyword.SourceId = Constants.SourceIdentifiers.PROFILE_API;
                    _ttvContext.DimPids.Add(dimPidOrcidPutCodeKeyword);

                    // Create FactFieldValues for keyword
                    factFieldValuesKeyword = _userProfileService.GetEmptyFactFieldValue();
                    factFieldValuesKeyword.DimUserProfile = dimUserProfile;
                    factFieldValuesKeyword.DimFieldDisplaySettings = dimFieldDisplaySettingsKeyword;
                    factFieldValuesKeyword.DimRegisteredDataSourceId = orcidRegisteredDataSourceId;
                    factFieldValuesKeyword.DimKeyword = dimKeyword;
                    factFieldValuesKeyword.DimPidIdOrcidPutCodeNavigation = dimPidOrcidPutCodeKeyword;
                    SetOrcidTimestamps(factFieldValuesKeyword, keyword.CreatedDate, keyword.LastModifiedDate, currentDateTime, isNew: true);
                    factFieldValuesKeyword.Show = _userProfileService.SetFactFieldValuesShow(dimUserProfile, Constants.FieldIdentifiers.PERSON_KEYWORD, logUserIdentification);
                    _ttvContext.FactFieldValues.Add(factFieldValuesKeyword);
                }
                statistics.TrackItem(factFieldValuesKeyword);
            }
            _ttvContext.ChangeTracker.AutoDetectChangesEnabled = true;
            keywords = null;



            // External identifier (=DimPid)
            List<OrcidExternalIdentifier> externalIdentifiers = new();
            try
            {
                externalIdentifiers = _orcidJsonParserService.GetExternalIdentifiers(orcidRecordJson);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.ORCID_RECORD_PARSE,
                        state: LogContent.ActionState.IN_PROGRESS,
                        error: true,
                        message: ex.ToString()));
            }
            // Get DimFieldDisplaySettings for external identifier
            DimFieldDisplaySetting dimFieldDisplaySettingsExternalIdentifier =
                dimUserProfile.DimFieldDisplaySettings.FirstOrDefault(dfdsKeyword => dfdsKeyword.FieldIdentifier == Constants.FieldIdentifiers.PERSON_EXTERNAL_IDENTIFIER);
            Dictionary<int, int> externalIdentifierPutCodeCounts = externalIdentifiers
                .Where(externalIdentifier => externalIdentifier.PutCode?.Value.HasValue == true)
                .GroupBy(externalIdentifier => externalIdentifier.PutCode.Value.Value)
                .ToDictionary(group => group.Key, group => group.Count());
            _ttvContext.ChangeTracker.AutoDetectChangesEnabled = false;
            foreach (OrcidExternalIdentifier externalIdentifier in externalIdentifiers)
            {
                int? putCode = externalIdentifier.PutCode?.Value;
                List<FactFieldValue> matchingExternalIdentifiers = putCode.HasValue
                    ? dimUserProfile.FactFieldValues.Where(ffv =>
                        ffv.DimFieldDisplaySettings == dimFieldDisplaySettingsExternalIdentifier &&
                        ffv.DimPidIdOrcidPutCode > 0 &&
                        ffv.DimPidIdOrcidPutCodeNavigation.PidContent == putCode.Value.ToString()).ToList()
                    : new List<FactFieldValue>();
                FactFieldValue factFieldValuesExternalIdentifier = matchingExternalIdentifiers.FirstOrDefault();

                if (factFieldValuesExternalIdentifier != null)
                {
                    orcidImportHelper.dimPidIds.Add(factFieldValuesExternalIdentifier.DimPidId);
                    bool hasUniquePutCodeMatch =
                        putCode > 0 &&
                        externalIdentifierPutCodeCounts[putCode.Value] == 1 &&
                        matchingExternalIdentifiers.Count == 1;
                    if (!hasUniquePutCodeMatch || !IsOrcidTimestampUnchanged(factFieldValuesExternalIdentifier, externalIdentifier.LastModifiedDate))
                    {
                        DimPid dimPid = factFieldValuesExternalIdentifier.DimPid;
                        dimPid.PidContent = Truncate(externalIdentifier.ExternalIdValue, 255);
                        dimPid.PidType = Truncate(externalIdentifier.ExternalIdType, 255);
                        dimPid.Modified = currentDateTime;
                        SetOrcidTimestamps(factFieldValuesExternalIdentifier, externalIdentifier.CreatedDate, externalIdentifier.LastModifiedDate, currentDateTime);
                    }
                }
                else
                {
                    // Create new DimPid (external identifier is stored into DimPid)
                    DimPid dimPid = _userProfileService.GetEmptyDimPid();
                    dimPid.PidContent = Truncate(externalIdentifier.ExternalIdValue, 255);
                    dimPid.PidType = Truncate(externalIdentifier.ExternalIdType, 255);
                    dimPid.DimKnownPersonId = dimUserProfile.DimKnownPersonId;
                    dimPid.SourceId = Constants.SourceIdentifiers.PROFILE_API;
                    _ttvContext.DimPids.Add(dimPid);

                    // Add ORCID put code into DimPid
                    DimPid dimPidOrcidPutCodeExternalIdentifier = _userProfileService.GetEmptyDimPid();
                    dimPidOrcidPutCodeExternalIdentifier.PidContent = externalIdentifier.PutCode.GetDbValue();
                    dimPidOrcidPutCodeExternalIdentifier.PidType = Constants.PidTypes.ORCID_PUT_CODE;
                    dimPidOrcidPutCodeExternalIdentifier.DimKnownPersonId = dimUserProfile.DimKnownPersonId;
                    dimPidOrcidPutCodeExternalIdentifier.SourceId = Constants.SourceIdentifiers.PROFILE_API;
                    _ttvContext.DimPids.Add(dimPidOrcidPutCodeExternalIdentifier);

                    // Create FactFieldValues for external identifier
                    factFieldValuesExternalIdentifier = _userProfileService.GetEmptyFactFieldValue();
                    factFieldValuesExternalIdentifier.DimUserProfile = dimUserProfile;
                    factFieldValuesExternalIdentifier.DimFieldDisplaySettings = dimFieldDisplaySettingsExternalIdentifier;
                    factFieldValuesExternalIdentifier.DimRegisteredDataSourceId = orcidRegisteredDataSourceId;
                    factFieldValuesExternalIdentifier.DimPid = dimPid;
                    factFieldValuesExternalIdentifier.DimPidIdOrcidPutCodeNavigation = dimPidOrcidPutCodeExternalIdentifier;
                    SetOrcidTimestamps(factFieldValuesExternalIdentifier, externalIdentifier.CreatedDate, externalIdentifier.LastModifiedDate, currentDateTime, isNew: true);
                    factFieldValuesExternalIdentifier.Show = _userProfileService.SetFactFieldValuesShow(dimUserProfile, Constants.FieldIdentifiers.PERSON_EXTERNAL_IDENTIFIER, logUserIdentification);
                    _ttvContext.FactFieldValues.Add(factFieldValuesExternalIdentifier);
                }
                statistics.TrackItem(factFieldValuesExternalIdentifier);
            }
            _ttvContext.ChangeTracker.AutoDetectChangesEnabled = true;
            externalIdentifiers = null;


            try
            {
                _ttvContext.ChangeTracker.AutoDetectChangesEnabled = false;

                // Remove names, which user has deleted in ORCID
                List<FactFieldValue> removableFfvDimNames =
                    dimUserProfile.FactFieldValues.Where(ffv =>
                        ffv.DimRegisteredDataSourceId == orcidRegisteredDataSourceId &&
                        ffv.DimNameId > 0 &&
                        !orcidImportHelper.dimNameIds.Contains(ffv.DimNameId)).ToList();
                foreach (FactFieldValue removableFfvDimName in removableFfvDimNames.Distinct())
                {
                    _ttvContext.FactFieldValues.Remove(removableFfvDimName);
                    _ttvContext.DimNames.Remove(removableFfvDimName.DimName);
                    if (removableFfvDimName.DimPidIdOrcidPutCode > 0)
                    {
                        _ttvContext.DimPids.Remove(removableFfvDimName.DimPidIdOrcidPutCodeNavigation);
                    }
                }

                // Remove web links, which user has deleted in ORCID
                List<FactFieldValue> removableFfvWebLinks =
                    dimUserProfile.FactFieldValues.Where(ffv =>
                        ffv.DimRegisteredDataSourceId == orcidRegisteredDataSourceId &&
                        ffv.DimWebLinkId > 0 &&
                        !orcidImportHelper.dimWebLinkIds.Contains(ffv.DimWebLinkId)).ToList();
                foreach (FactFieldValue removableFfvWebLink in removableFfvWebLinks.Distinct())
                {
                    _ttvContext.FactFieldValues.Remove(removableFfvWebLink);
                    _ttvContext.DimWebLinks.Remove(removableFfvWebLink.DimWebLink);
                    if (removableFfvWebLink.DimPidIdOrcidPutCode > 0)
                    {
                        _ttvContext.DimPids.Remove(removableFfvWebLink.DimPidIdOrcidPutCodeNavigation);
                    }
                }

                // Remove researcher descriptions, which user has deleted in ORCID
                List<FactFieldValue> removableFfvResearcherDescriptions =
                    dimUserProfile.FactFieldValues.Where(ffv =>
                        ffv.DimRegisteredDataSourceId == orcidRegisteredDataSourceId &&
                        ffv.DimResearcherDescriptionId > 0 &&
                        !orcidImportHelper.dimResearcherDescriptionIds.Contains(ffv.DimResearcherDescriptionId)).ToList();
                foreach (FactFieldValue removableFfvResearcherDescription in removableFfvResearcherDescriptions.Distinct())
                {
                    _ttvContext.FactFieldValues.Remove(removableFfvResearcherDescription);
                    _ttvContext.DimResearcherDescriptions.Remove(removableFfvResearcherDescription.DimResearcherDescription);
                    if (removableFfvResearcherDescription.DimPidIdOrcidPutCode > 0)
                    {
                        _ttvContext.DimPids.Remove(removableFfvResearcherDescription.DimPidIdOrcidPutCodeNavigation);
                    }
                }

                // Remove email addresses, which user has deleted in ORCID
                List<FactFieldValue> removableFfvEmails =
                    dimUserProfile.FactFieldValues.Where(ffv =>
                        ffv.DimRegisteredDataSourceId == orcidRegisteredDataSourceId &&
                        ffv.DimEmailAddrressId > 0 &&
                        !orcidImportHelper.dimEmailAddressIds.Contains(ffv.DimEmailAddrressId)).ToList();
                foreach (FactFieldValue removableFfvEmail in removableFfvEmails.Distinct())
                {
                    _ttvContext.FactFieldValues.Remove(removableFfvEmail);
                    _ttvContext.DimEmailAddrresses.Remove(removableFfvEmail.DimEmailAddrress);
                    if (removableFfvEmail.DimPidIdOrcidPutCode > 0)
                    {
                        _ttvContext.DimPids.Remove(removableFfvEmail.DimPidIdOrcidPutCodeNavigation);
                    }
                }

                // Remove keywords, which user has deleted in ORCID
                List<FactFieldValue> removableFfvKeywords =
                    dimUserProfile.FactFieldValues.Where(ffv =>
                        ffv.DimRegisteredDataSourceId == orcidRegisteredDataSourceId &&
                        ffv.DimKeywordId > 0 &&
                        !orcidImportHelper.dimKeywordIds.Contains(ffv.DimKeywordId)).ToList();
                foreach (FactFieldValue removableFfvKeyword in removableFfvKeywords.Distinct())
                {
                    _ttvContext.FactFieldValues.Remove(removableFfvKeyword);
                    _ttvContext.DimKeywords.Remove(removableFfvKeyword.DimKeyword);
                    if (removableFfvKeyword.DimPidIdOrcidPutCode > 0)
                    {
                        _ttvContext.DimPids.Remove(removableFfvKeyword.DimPidIdOrcidPutCodeNavigation);
                    }
                }

                // Remove external identifiers, which user has deleted in ORCID
                List<FactFieldValue> removableFfvExternalIdentifiers =
                    dimUserProfile.FactFieldValues.Where(ffv =>
                        ffv.DimRegisteredDataSourceId == orcidRegisteredDataSourceId &&
                        ffv.DimPidId > 0 &&
                        !orcidImportHelper.dimPidIds.Contains(ffv.DimPidId)).ToList();
                foreach (FactFieldValue removableFfvExternalIdentifier in removableFfvExternalIdentifiers.Distinct())
                {
                    _ttvContext.FactFieldValues.Remove(removableFfvExternalIdentifier);
                    _ttvContext.DimPids.Remove(removableFfvExternalIdentifier.DimPid);
                    if (removableFfvExternalIdentifier.DimPidIdOrcidPutCode > 0)
                    {
                        _ttvContext.DimPids.Remove(removableFfvExternalIdentifier.DimPidIdOrcidPutCodeNavigation);
                    }
                }
            }
            finally
            {
                _ttvContext.ChangeTracker.AutoDetectChangesEnabled = true;
            }

            statistics.CaptureChanges(_ttvContext);
            await _ttvContext.SaveChangesAsync();
        }

        /*
         * Import ORCID "activities-summary" section into user profile and save.
         * DimDates must be added before calling this.
         */
        private async Task ImportOrcidActivitiesSection(
            int userprofileId,
            string orcidRecordJson,
            List<OrcidResearchActivity> orcidWorksResearchActivities,
            int orcidRegisteredDataSourceId,
            DateTime currentDateTime,
            LogUserIdentification logUserIdentification,
            OrcidImportStatistics statistics)
        {
            DimUserProfile dimUserProfile = await GetUserProfileWithOrcidActivityData(userprofileId, orcidRegisteredDataSourceId);

            // Helper object to store processed IDs, used when deciding what data needs to be removed.
            OrcidImportHelper orcidImportHelper = new();



            // Education
            List<OrcidEducation> educations = new();
            try
            {
                educations = _orcidJsonParserService.GetEducations(orcidRecordJson);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.ORCID_RECORD_PARSE,
                        state: LogContent.ActionState.IN_PROGRESS,
                        error: true,
                        message: ex.ToString()));
            }
            // Get DimFieldDisplaySettings for education
            DimFieldDisplaySetting dimFieldDisplaySettingsEducation =
                dimUserProfile.DimFieldDisplaySettings.FirstOrDefault(dfdsEducation => dfdsEducation.FieldIdentifier == Constants.FieldIdentifiers.ACTIVITY_EDUCATION);
            Dictionary<int, int> educationPutCodeCounts = educations
                .Where(education => education.PutCode?.Value.HasValue == true)
                .GroupBy(education => education.PutCode.Value.Value)
                .ToDictionary(group => group.Key, group => group.Count());
            _ttvContext.ChangeTracker.AutoDetectChangesEnabled = false;
            foreach (OrcidEducation education in educations)
            {
                // Check if FactFieldValues contains entry, which points to ORCID put code value in DimEducation
                int? putCode = education.PutCode?.Value;
                string putCodeValue = education.PutCode?.Value.ToString() ?? string.Empty;
                List<FactFieldValue> matchingEducations =
                    dimUserProfile.FactFieldValues.Where(ffv =>
                        ffv.DimFieldDisplaySettings == dimFieldDisplaySettingsEducation &&
                        ffv.DimPidIdOrcidPutCode > 0 &&
                        ffv.DimPidIdOrcidPutCodeNavigation.PidContent == putCodeValue).ToList();
                FactFieldValue factFieldValuesEducation = matchingEducations.FirstOrDefault();

                if (factFieldValuesEducation != null &&
                    putCode > 0 &&
                    educationPutCodeCounts[putCode.Value] == 1 &&
                    matchingEducations.Count == 1 &&
                    IsOrcidTimestampUnchanged(factFieldValuesEducation, education.LastModifiedDate))
                {
                    orcidImportHelper.dimEducationIds.Add(factFieldValuesEducation.DimEducationId);
                    statistics.TrackItem(factFieldValuesEducation);
                    continue;
                }

                // Start date
                DimDate educationStartDate = await _ttvContext.DimDates
                    .FirstOrDefaultAsync(dd => dd.Year == education.StartDate.Year && dd.Month == education.StartDate.Month && dd.Day == education.StartDate.Day);

                // End date
                DimDate educationEndDate = await _ttvContext.DimDates
                    .FirstOrDefaultAsync(ed => ed.Year == education.EndDate.Year && ed.Month == education.EndDate.Month && ed.Day == education.EndDate.Day);

                if (factFieldValuesEducation != null)
                {
                    // Update existing DimEducation
                    DimEducation dimEducation = factFieldValuesEducation.DimEducation;
                    dimEducation.NameEn = education.RoleTitle;
                    dimEducation.DegreeGrantingInstitutionName = education.OrganizationName;
                    dimEducation.DimStartDateNavigation = educationStartDate;
                    dimEducation.DimEndDateNavigation = educationEndDate;
                    dimEducation.Modified = currentDateTime;
                    // Update existing FactFieldValue
                    SetOrcidTimestamps(factFieldValuesEducation, education.CreatedDate, education.LastModifiedDate, currentDateTime);
                    // Mark as processed
                    orcidImportHelper.dimEducationIds.Add(factFieldValuesEducation.DimEducationId);
                }
                else
                {
                    // Create new DimEducation
                    DimEducation dimEducation = new()
                    {
                        NameEn = education.RoleTitle,
                        DegreeGrantingInstitutionName = education.OrganizationName,
                        DimStartDateNavigation = educationStartDate,
                        DimEndDateNavigation = educationEndDate,
                        SourceId = Constants.SourceIdentifiers.PROFILE_API,
                        SourceDescription = Constants.SourceDescriptions.PROFILE_API,
                        DimKnownPersonId = dimUserProfile.DimKnownPersonId,
                        DimRegisteredDataSourceId = orcidRegisteredDataSourceId,
                        Created = currentDateTime,
                        Modified = currentDateTime
                    };
                    _ttvContext.DimEducations.Add(dimEducation);

                    // Add education ORCID put code into DimPid
                    DimPid dimPidOrcidPutCodeEducation = _userProfileService.GetEmptyDimPid();
                    dimPidOrcidPutCodeEducation.PidContent = education.PutCode.GetDbValue();
                    dimPidOrcidPutCodeEducation.PidType = Constants.PidTypes.ORCID_PUT_CODE;
                    dimPidOrcidPutCodeEducation.DimKnownPersonId = dimUserProfile.DimKnownPersonId;
                    dimPidOrcidPutCodeEducation.SourceId = Constants.SourceIdentifiers.PROFILE_API;
                    _ttvContext.DimPids.Add(dimPidOrcidPutCodeEducation);

                    // Create FactFieldValues for education
                    factFieldValuesEducation = _userProfileService.GetEmptyFactFieldValue();
                    factFieldValuesEducation.DimUserProfile = dimUserProfile;
                    factFieldValuesEducation.DimFieldDisplaySettings = dimFieldDisplaySettingsEducation;
                    factFieldValuesEducation.DimRegisteredDataSourceId = orcidRegisteredDataSourceId;
                    factFieldValuesEducation.DimEducation = dimEducation;
                    factFieldValuesEducation.DimPidIdOrcidPutCodeNavigation = dimPidOrcidPutCodeEducation;
                    SetOrcidTimestamps(factFieldValuesEducation, education.CreatedDate, education.LastModifiedDate, currentDateTime, isNew: true);
                    factFieldValuesEducation.Show = _userProfileService.SetFactFieldValuesShow(dimUserProfile, Constants.FieldIdentifiers.ACTIVITY_EDUCATION, logUserIdentification);
                    _ttvContext.FactFieldValues.Add(factFieldValuesEducation);
                }
                statistics.TrackItem(factFieldValuesEducation);
            }
            _ttvContext.ChangeTracker.AutoDetectChangesEnabled = true;
            educations = null;



            // Employment (Affiliation in Ttv database)
            List<OrcidEmployment> employments = new();
            try
            {
                employments = _orcidJsonParserService.GetEmployments(orcidRecordJson);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.ORCID_RECORD_PARSE,
                        state: LogContent.ActionState.IN_PROGRESS,
                        error: true,
                        message: ex.ToString()));
            }
            // Get DimFieldDisplaySettings for affiliation
            DimFieldDisplaySetting dimFieldDisplaySettingsAffiliation =
                dimUserProfile.DimFieldDisplaySettings.FirstOrDefault(dfdsAffiliation => dfdsAffiliation.FieldIdentifier == Constants.FieldIdentifiers.ACTIVITY_AFFILIATION);
            Dictionary<int, int> employmentPutCodeCounts = employments
                .Where(employment => employment.PutCode?.Value.HasValue == true)
                .GroupBy(employment => employment.PutCode.Value.Value)
                .ToDictionary(group => group.Key, group => group.Count());
            _ttvContext.ChangeTracker.AutoDetectChangesEnabled = false;
            foreach (OrcidEmployment employment in employments)
            {
                int? putCode = employment.PutCode?.Value;
                string putCodeValue = employment.PutCode?.Value.ToString() ?? string.Empty;
                List<FactFieldValue> matchingAffiliations = dimUserProfile.FactFieldValues.Where(ffv =>
                    ffv.DimFieldDisplaySettings == dimFieldDisplaySettingsAffiliation &&
                    ffv.DimPidIdOrcidPutCode > 0 &&
                    ffv.DimPidIdOrcidPutCodeNavigation.PidContent == putCodeValue).ToList();
                FactFieldValue factFieldValuesAffiliation = matchingAffiliations.FirstOrDefault();

                if (factFieldValuesAffiliation != null &&
                    putCode > 0 &&
                    employmentPutCodeCounts[putCode.Value] == 1 &&
                    matchingAffiliations.Count == 1 &&
                    IsOrcidTimestampUnchanged(factFieldValuesAffiliation, employment.LastModifiedDate))
                {
                    orcidImportHelper.dimAffiliationIds.Add(factFieldValuesAffiliation.DimAffiliationId);
                    statistics.TrackItem(factFieldValuesAffiliation);
                    continue;
                }

                // Trim position name to max 255 characters to prevent DB error
                if (employment.RoleTitle != null && employment.RoleTitle.Length > 255)
                {
                    employment.RoleTitle = employment.RoleTitle.Substring(0, 255);
                }

                /*
                 * Organization handling.
                 * Search organization identifier from DimPid based on ORCID's disambiguated-organization-identifier data.
                 * If organization identifier is found in DimPid, use the linked DimOrganization.
                 * If organization identifier is not found, add organization name into DimIdentifierlessData as type 'organization_name'.
                 * 
                 * Department name handling.
                 * ORCID employment may contain 'department-name'. Add deparment-name into DimIdentifierlessData as type 'organization_unit'.
                 */

                // Search organization identifier from DimPid based on ORCID's disambiguated-organization-identifier data.
                int? dimOrganization_id_affiliation = await _organizationHandlerService.FindOrganizationIdByOrcidDisambiguationIdentifier(
                        orcidDisambiguatedOrganizationIdentifier: employment.DisambiguatedOrganizationIdentifier,
                        orcidDisambiguationSource: employment.DisambiguationSource
                    );

                // Start date
                DimDate employmentStartDate = await _ttvContext.DimDates
                    .FirstOrDefaultAsync(dd => dd.Year == employment.StartDate.Year && dd.Month == employment.StartDate.Month && dd.Day == employment.StartDate.Day);

                // End date
                DimDate employmentEndDate = await _ttvContext.DimDates
                    .FirstOrDefaultAsync(dd => dd.Year == employment.EndDate.Year && dd.Month == employment.EndDate.Month && dd.Day == employment.EndDate.Day);

                /*
                 * Check if affiliation already exists in profile.
                 */
                bool departmentHandled = false;
                if (factFieldValuesAffiliation != null)
                {
                    orcidImportHelper.dimAffiliationIds.Add(factFieldValuesAffiliation.DimAffiliationId);
                    SetOrcidTimestamps(factFieldValuesAffiliation, employment.CreatedDate, employment.LastModifiedDate, currentDateTime);
                    /*
                     * Affiliation already exists in profile, update.
                     */
                    DimAffiliation dimAffiliation_existing = factFieldValuesAffiliation.DimAffiliation;
                    dimAffiliation_existing.PositionNameEn = employment.RoleTitle;
                    dimAffiliation_existing.StartDateNavigation = employmentStartDate;
                    dimAffiliation_existing.EndDateNavigation = employmentEndDate;
                    dimAffiliation_existing.Modified = currentDateTime;

                    /*
                     * Update organization relation or identifierless data for existing affiliation.
                     */
                    if (dimOrganization_id_affiliation != null && dimOrganization_id_affiliation > 0)
                    {
                        /*
                         * Affiliation relates directly to DimOrganization.
                         */
                        dimAffiliation_existing.DimOrganizationId = (int)dimOrganization_id_affiliation;

                        /*
                         * When affiliation has related DimOrganization, possibly existing DimIdentifierlessData of type organization_name must be removed.
                         * That will change the primary key of FactFieldValue, which must be recreated.
                         */
                        if (factFieldValuesAffiliation.DimIdentifierlessDataId != -1 && factFieldValuesAffiliation.DimIdentifierlessData.Type == Constants.IdentifierlessDataTypes.ORGANIZATION_NAME)
                        {
                            // Create new FactFieldValues for affiliation and delete old
                            FactFieldValue factFieldValuesAffiliationNew = _userProfileService.GetEmptyFactFieldValue();
                            factFieldValuesAffiliationNew.DimIdentifierlessDataId = -1;
                            factFieldValuesAffiliationNew.DimUserProfile = factFieldValuesAffiliation.DimUserProfile;
                            factFieldValuesAffiliationNew.DimFieldDisplaySettings = factFieldValuesAffiliation.DimFieldDisplaySettings;
                            factFieldValuesAffiliationNew.DimRegisteredDataSourceId = factFieldValuesAffiliation.DimRegisteredDataSourceId;
                            factFieldValuesAffiliationNew.DimAffiliation = factFieldValuesAffiliation.DimAffiliation;
                            factFieldValuesAffiliationNew.DimPidIdOrcidPutCodeNavigation = factFieldValuesAffiliation.DimPidIdOrcidPutCodeNavigation;
                            factFieldValuesAffiliationNew.Show = factFieldValuesAffiliation.Show;
                            factFieldValuesAffiliationNew.PrimaryValue = factFieldValuesAffiliation.PrimaryValue;
                            factFieldValuesAffiliationNew.Created = factFieldValuesAffiliation.Created;
                            factFieldValuesAffiliationNew.Modified = factFieldValuesAffiliation.Modified;
                            factFieldValuesAffiliationNew.SourceId = factFieldValuesAffiliation.SourceId;
                            factFieldValuesAffiliationNew.SourceDescription = factFieldValuesAffiliation.SourceDescription;
                            if (!string.IsNullOrWhiteSpace(employment.DepartmentName))
                            {
                                DimIdentifierlessDatum department = _organizationHandlerService.CreateIdentifierlessData_OrganizationUnit(
                                    parentDimIdentifierlessData: null,
                                    nameFi: "",
                                    nameEn: employment.DepartmentName,
                                    nameSv: "");
                                _ttvContext.DimIdentifierlessData.Add(department);
                                factFieldValuesAffiliationNew.DimIdentifierlessData = department;
                                departmentHandled = true;
                            }
                            _ttvContext.Add(factFieldValuesAffiliationNew);
                            _ttvContext.FactFieldValues.Remove(factFieldValuesAffiliation);
                            _ttvContext.DimIdentifierlessData.RemoveRange(factFieldValuesAffiliation.DimIdentifierlessData.InverseDimIdentifierlessData);
                            _ttvContext.DimIdentifierlessData.Remove(factFieldValuesAffiliation.DimIdentifierlessData);
                            factFieldValuesAffiliation = factFieldValuesAffiliationNew;
                        }
                    }
                    else
                    {
                        /*
                         * Affiliation does not relate directly to any DimOrganization.
                         * Update or create relation to DimIdentifierlessData via FactFieldValues.
                         */
                        if (factFieldValuesAffiliation.DimIdentifierlessDataId != -1 && factFieldValuesAffiliation.DimIdentifierlessData.Type == Constants.IdentifierlessDataTypes.ORGANIZATION_NAME)
                        {
                            /*
                             * Update organization name in existing DimIdentifierlessData.
                             */
                            factFieldValuesAffiliation.DimIdentifierlessData.ValueEn = employment.OrganizationName;
                            factFieldValuesAffiliation.DimIdentifierlessData.UnlinkedIdentifier =
                                _organizationHandlerService.GetUnlinkedIdentifierFromOrcidDisambiguation(
                                    orcidDisambiguationSource: employment.DisambiguationSource,
                                    orcidDisambiguatedOrganizationIdentifier: employment.DisambiguatedOrganizationIdentifier);
                        }
                        else
                        {
                            /*
                             * Create new DimIdentifierlessData for organization name.
                             * That will change the primary key of FactFieldValue, which must be recreated.
                             */

                            // Make sure DimAffiliation does not reference DimOrganization
                            factFieldValuesAffiliation.DimAffiliation.DimOrganizationId = -1;

                            DimIdentifierlessDatum dimIdentifierlessDatum_affiliation_organization_name =
                                _organizationHandlerService.CreateIdentifierlessData_OrganizationName(
                                    nameFi: "",
                                    nameEn: employment.OrganizationName,
                                    nameSv: "",
                                    orcidDisambiguationSource: employment.DisambiguationSource,
                                    orcidDisambiguatedOrganizationIdentifier: employment.DisambiguatedOrganizationIdentifier);
                            _ttvContext.DimIdentifierlessData.Add(dimIdentifierlessDatum_affiliation_organization_name);


                            // Create new FactFieldValues for affiliation and delete old
                            FactFieldValue factFieldValuesAffiliationNew = _userProfileService.GetEmptyFactFieldValue();
                            factFieldValuesAffiliationNew.DimIdentifierlessData = dimIdentifierlessDatum_affiliation_organization_name;
                            factFieldValuesAffiliationNew.DimUserProfile = factFieldValuesAffiliation.DimUserProfile;
                            factFieldValuesAffiliationNew.DimFieldDisplaySettings = factFieldValuesAffiliation.DimFieldDisplaySettings;
                            factFieldValuesAffiliationNew.DimRegisteredDataSourceId = factFieldValuesAffiliation.DimRegisteredDataSourceId;
                            factFieldValuesAffiliationNew.DimAffiliation = factFieldValuesAffiliation.DimAffiliation;
                            factFieldValuesAffiliationNew.DimPidIdOrcidPutCodeNavigation = factFieldValuesAffiliation.DimPidIdOrcidPutCodeNavigation;
                            factFieldValuesAffiliationNew.Show = factFieldValuesAffiliation.Show;
                            factFieldValuesAffiliationNew.PrimaryValue = factFieldValuesAffiliation.PrimaryValue;
                            factFieldValuesAffiliationNew.Created = factFieldValuesAffiliation.Created;
                            factFieldValuesAffiliationNew.Modified = factFieldValuesAffiliation.Modified;
                            factFieldValuesAffiliationNew.SourceId = factFieldValuesAffiliation.SourceId;
                            factFieldValuesAffiliationNew.SourceDescription = factFieldValuesAffiliation.SourceDescription;

                            _ttvContext.Add(factFieldValuesAffiliationNew);
                            _ttvContext.FactFieldValues.Remove(factFieldValuesAffiliation);
                            if (factFieldValuesAffiliation.DimIdentifierlessDataId > 0 &&
                                factFieldValuesAffiliation.DimIdentifierlessData.Type == Constants.IdentifierlessDataTypes.ORGANIZATION_UNIT)
                            {
                                _ttvContext.DimIdentifierlessData.Remove(factFieldValuesAffiliation.DimIdentifierlessData);
                            }
                            factFieldValuesAffiliation = factFieldValuesAffiliationNew;
                        }
                    }
                }
                else
                {
                    /*
                     * Affiliation does not yet exist in profile. Create new.
                     */
                    DimAffiliation dimAffiliation_new = new()
                    {
                        DimOrganizationId = -1,
                        StartDateNavigation = employmentStartDate,
                        EndDateNavigation = employmentEndDate,
                        PositionNameEn = employment.RoleTitle,
                        AffiliationTypeFi = "",
                        AffiliationTypeEn = "",
                        AffiliationTypeSv = "",
                        SourceId = Constants.SourceIdentifiers.PROFILE_API,
                        SourceDescription = Constants.SourceDescriptions.PROFILE_API,
                        DimKnownPersonId = dimUserProfile.DimKnownPersonId,
                        DimRegisteredDataSourceId = orcidRegisteredDataSourceId,
                        Created = currentDateTime,
                        Modified = currentDateTime
                    };

                    // If organization was found, add relation
                    if (dimOrganization_id_affiliation != null && dimOrganization_id_affiliation > 0)
                    {
                        dimAffiliation_new.DimOrganizationId = (int)dimOrganization_id_affiliation;
                    }
                    _ttvContext.DimAffiliations.Add(dimAffiliation_new);

                    // Add affiliation ORCID put code into DimPid
                    DimPid dimPidOrcidPutCodeAffiliation = _userProfileService.GetEmptyDimPid();
                    dimPidOrcidPutCodeAffiliation.PidContent = employment.PutCode.GetDbValue();
                    dimPidOrcidPutCodeAffiliation.PidType = Constants.PidTypes.ORCID_PUT_CODE;
                    dimPidOrcidPutCodeAffiliation.DimKnownPersonId = dimUserProfile.DimKnownPersonId;
                    dimPidOrcidPutCodeAffiliation.SourceId = Constants.SourceIdentifiers.PROFILE_API;
                    _ttvContext.DimPids.Add(dimPidOrcidPutCodeAffiliation);

                    // Create FactFieldValues for affiliation
                    factFieldValuesAffiliation = _userProfileService.GetEmptyFactFieldValue();
                    factFieldValuesAffiliation.DimUserProfile = dimUserProfile;
                    factFieldValuesAffiliation.DimFieldDisplaySettings = dimFieldDisplaySettingsAffiliation;
                    factFieldValuesAffiliation.DimRegisteredDataSourceId = orcidRegisteredDataSourceId;
                    factFieldValuesAffiliation.DimAffiliation = dimAffiliation_new;
                    factFieldValuesAffiliation.DimPidIdOrcidPutCodeNavigation = dimPidOrcidPutCodeAffiliation;
                    SetOrcidTimestamps(factFieldValuesAffiliation, employment.CreatedDate, employment.LastModifiedDate, currentDateTime, isNew: true);
                    factFieldValuesAffiliation.Show = _userProfileService.SetFactFieldValuesShow(dimUserProfile, Constants.FieldIdentifiers.ACTIVITY_AFFILIATION, logUserIdentification);

                    // If organization was not found, add organization_name into DimIdentifierlessData
                    if (dimOrganization_id_affiliation == null || dimOrganization_id_affiliation == -1)
                    {
                        DimIdentifierlessDatum dimIdentifierlessData_oganizationName =
                            _organizationHandlerService.CreateIdentifierlessData_OrganizationName(
                                nameFi: "",
                                nameEn: employment.OrganizationName,
                                nameSv: "",
                                orcidDisambiguationSource: employment.DisambiguationSource,
                                orcidDisambiguatedOrganizationIdentifier: employment.DisambiguatedOrganizationIdentifier);
                        _ttvContext.DimIdentifierlessData.Add(dimIdentifierlessData_oganizationName);
                        factFieldValuesAffiliation.DimIdentifierlessData = dimIdentifierlessData_oganizationName;
                    }

                    _ttvContext.FactFieldValues.Add(factFieldValuesAffiliation);
                }

                /*
                 * Affiliation department name handling
                 */
                if (!departmentHandled && !string.IsNullOrWhiteSpace(employment.DepartmentName))
                {
                    _organizationHandlerService.DepartmentNameHandling(
                        ffv: factFieldValuesAffiliation,
                        departmentNameFi: "",
                        departmentNameEn: employment.DepartmentName,
                        departmentNameSv: "");
                }
                statistics.TrackItem(factFieldValuesAffiliation);
            }
            _ttvContext.ChangeTracker.AutoDetectChangesEnabled = true;
            employments = null;



            // Funding
            List<OrcidFunding> orcidFundings = new();
            try
            {
                orcidFundings = _orcidJsonParserService.GetFundings(orcidRecordJson);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.ORCID_RECORD_PARSE,
                        state: LogContent.ActionState.IN_PROGRESS,
                        error: true,
                        message: ex.ToString()));
            }
            // Get DimFieldDisplaySettings for orcid publication
            DimFieldDisplaySetting dimFieldDisplaySettingsOrcidFunding =
                dimUserProfile.DimFieldDisplaySettings.FirstOrDefault(dfdsPublication => dfdsPublication.FieldIdentifier == Constants.FieldIdentifiers.ACTIVITY_FUNDING_DECISION);
            Dictionary<int, int> fundingPutCodeCounts = orcidFundings
                .Where(funding => funding.PutCode?.Value.HasValue == true)
                .GroupBy(funding => funding.PutCode.Value.Value)
                .ToDictionary(group => group.Key, group => group.Count());
            DimReferencedatum dimReferencedata_award = null;
            DimReferencedatum dimReferencedata_contract = null;
            DimReferencedatum dimReferencedata_grant = null;
            DimReferencedatum dimReferencedata_salaryAward = null;
            bool fundingReferenceDataLoaded = false;
            _ttvContext.ChangeTracker.AutoDetectChangesEnabled = false;
            foreach (OrcidFunding orcidFunding in orcidFundings)
            {
                // Check if FactFieldValues contains entry, which points to ORCID put code value in DimProfileOnlyFundingDecision
                int? putCode = orcidFunding.PutCode?.Value;
                string putCodeValue = orcidFunding.PutCode?.Value.ToString() ?? string.Empty;
                List<FactFieldValue> matchingFundings =
                    dimUserProfile.FactFieldValues.Where(ffv =>
                        ffv.DimFieldDisplaySettings == dimFieldDisplaySettingsOrcidFunding &&
                        ffv.DimPidIdOrcidPutCode > 0 &&
                        ffv.DimPidIdOrcidPutCodeNavigation.PidContent == putCodeValue).ToList();
                FactFieldValue factFieldValuesProfileOnlyFundingDecision = matchingFundings.FirstOrDefault();

                if (factFieldValuesProfileOnlyFundingDecision != null &&
                    putCode > 0 &&
                    fundingPutCodeCounts[putCode.Value] == 1 &&
                    matchingFundings.Count == 1 &&
                    IsOrcidTimestampUnchanged(factFieldValuesProfileOnlyFundingDecision, orcidFunding.LastModifiedDate))
                {
                    orcidImportHelper.dimProfileOnlyFundingDecisionIds.Add(
                        factFieldValuesProfileOnlyFundingDecision.DimProfileOnlyFundingDecisionId);
                    statistics.TrackItem(factFieldValuesProfileOnlyFundingDecision);
                    continue;
                }

                // Search organization identifier from DimPid based on ORCID's disambiguated-organization-identifier data.
                int? dimOrganization_id_funding = await _organizationHandlerService.FindOrganizationIdByOrcidDisambiguationIdentifier(
                        orcidDisambiguatedOrganizationIdentifier: orcidFunding.DisambiguatedOrganizationIdentifier,
                        orcidDisambiguationSource: orcidFunding.DisambiguationSource
                    );

                // Start date
                DimDate fundingStartDate = await _ttvContext.DimDates
                    .FirstOrDefaultAsync(dd => dd.Year == orcidFunding.StartDate.Year && dd.Month == orcidFunding.StartDate.Month && dd.Day == orcidFunding.StartDate.Day);

                // End date
                DimDate fundingEndDate = await _ttvContext.DimDates
                    .FirstOrDefaultAsync(dd => dd.Year == orcidFunding.EndDate.Year && dd.Month == orcidFunding.EndDate.Month && dd.Day == orcidFunding.EndDate.Day);

                if (factFieldValuesProfileOnlyFundingDecision != null)
                {
                    SetOrcidTimestamps(factFieldValuesProfileOnlyFundingDecision, orcidFunding.CreatedDate, orcidFunding.LastModifiedDate, currentDateTime);
                    // Update existing DimProfileOnlyFundingDecision
                    DimProfileOnlyFundingDecision dimProfileOnlyFundingDecision_existing = factFieldValuesProfileOnlyFundingDecision.DimProfileOnlyFundingDecision;
                    dimProfileOnlyFundingDecision_existing.NameEn = orcidFunding.Name;
                    dimProfileOnlyFundingDecision_existing.DimDateIdStartNavigation = fundingStartDate;
                    dimProfileOnlyFundingDecision_existing.DimDateIdEndNavigation = fundingEndDate;
                    dimProfileOnlyFundingDecision_existing.SourceDescription = orcidFunding.Path;
                    // Related DimWebLink
                    if (!string.IsNullOrWhiteSpace(orcidFunding.Url))
                    {
                        // URL exists, add or update DimWebLink
                        if (dimProfileOnlyFundingDecision_existing.DimWebLinks.Count() == 0)
                        {
                            // Add DimWebLink
                            DimWebLink datasetWebLink = GetDimWebLink(
                                url: orcidFunding.Url,
                                currentDateTime: currentDateTime,
                                dimKnownPerson: dimUserProfile.DimKnownPerson,
                                dimProfileOnlyFundingDecision: dimProfileOnlyFundingDecision_existing
                            );
                            _ttvContext.DimWebLinks.Add(datasetWebLink);
                            dimProfileOnlyFundingDecision_existing.DimWebLinks.Add(datasetWebLink);
                        }
                        else
                        {
                            // Update DimWebLink
                            DimWebLink datasetWebLink = dimProfileOnlyFundingDecision_existing.DimWebLinks.First();
                            datasetWebLink.Url = TruncateUrl(orcidFunding.Url);
                            datasetWebLink.Modified = currentDateTime;
                        }
                    }
                    else
                    {
                        // URL does not exist, delete DimWebLink
                        if (dimProfileOnlyFundingDecision_existing.DimWebLinks.Count() > 0)
                        {
                            _ttvContext.DimWebLinks.Remove(dimProfileOnlyFundingDecision_existing.DimWebLinks.First());
                        }
                    }

                    /*
                     * Update organization relation or identifierless data for existing funding.
                     */
                    if (dimOrganization_id_funding != null && dimOrganization_id_funding > 0)
                    {
                        /*
                         * Funding relates directly to DimOrganization.
                         */
                        dimProfileOnlyFundingDecision_existing.DimOrganizationIdFunder = (int)dimOrganization_id_funding;

                        /*
                         * When funding has related DimOrganization, possibly existing DimIdentifierlessData of type organization_name must be removed.
                         * That will change the primary key of FactFieldValue, which must be recreated.
                         */
                        if (factFieldValuesProfileOnlyFundingDecision.DimIdentifierlessDataId != -1 && factFieldValuesProfileOnlyFundingDecision.DimIdentifierlessData.Type == Constants.IdentifierlessDataTypes.ORGANIZATION_NAME)
                        {
                            // Create new FactFieldValues for activity and delete old
                            FactFieldValue factFieldValuesProfileOnlyFundingDecisionNew = _userProfileService.GetEmptyFactFieldValue();
                            factFieldValuesProfileOnlyFundingDecisionNew.DimIdentifierlessDataId = -1;
                            factFieldValuesProfileOnlyFundingDecisionNew.DimUserProfile = factFieldValuesProfileOnlyFundingDecision.DimUserProfile;
                            factFieldValuesProfileOnlyFundingDecisionNew.DimFieldDisplaySettings = factFieldValuesProfileOnlyFundingDecision.DimFieldDisplaySettings;
                            factFieldValuesProfileOnlyFundingDecisionNew.DimRegisteredDataSourceId = factFieldValuesProfileOnlyFundingDecision.DimRegisteredDataSourceId;
                            factFieldValuesProfileOnlyFundingDecisionNew.DimProfileOnlyFundingDecision = factFieldValuesProfileOnlyFundingDecision.DimProfileOnlyFundingDecision;
                            factFieldValuesProfileOnlyFundingDecisionNew.DimPidIdOrcidPutCodeNavigation = factFieldValuesProfileOnlyFundingDecision.DimPidIdOrcidPutCodeNavigation;
                            factFieldValuesProfileOnlyFundingDecisionNew.Show = factFieldValuesProfileOnlyFundingDecision.Show;
                            factFieldValuesProfileOnlyFundingDecisionNew.PrimaryValue = factFieldValuesProfileOnlyFundingDecision.PrimaryValue;
                            factFieldValuesProfileOnlyFundingDecisionNew.Created = factFieldValuesProfileOnlyFundingDecision.Created;
                            factFieldValuesProfileOnlyFundingDecisionNew.Modified = factFieldValuesProfileOnlyFundingDecision.Modified;
                            factFieldValuesProfileOnlyFundingDecisionNew.SourceId = factFieldValuesProfileOnlyFundingDecision.SourceId;
                            factFieldValuesProfileOnlyFundingDecisionNew.SourceDescription = factFieldValuesProfileOnlyFundingDecision.SourceDescription;
                            _ttvContext.Add(factFieldValuesProfileOnlyFundingDecisionNew);
                            _ttvContext.FactFieldValues.Remove(factFieldValuesProfileOnlyFundingDecision);
                            _ttvContext.DimIdentifierlessData.Remove(factFieldValuesProfileOnlyFundingDecision.DimIdentifierlessData);
                        }
                    }
                    else
                    {
                        /*
                         * Funding does not relate directly to any DimOrganization.
                         * Update or create relation to DimIdentifierlessData via FactFieldValues.
                         */
                        if (factFieldValuesProfileOnlyFundingDecision.DimIdentifierlessDataId != -1 && factFieldValuesProfileOnlyFundingDecision.DimIdentifierlessData.Type == Constants.IdentifierlessDataTypes.ORGANIZATION_NAME)
                        {
                            /*
                             * Update organization name in existing DimIdentifierlessData.
                             */
                            factFieldValuesProfileOnlyFundingDecision.DimIdentifierlessData.ValueEn = orcidFunding.OrganizationName;
                            factFieldValuesProfileOnlyFundingDecision.DimIdentifierlessData.UnlinkedIdentifier =
                                _organizationHandlerService.GetUnlinkedIdentifierFromOrcidDisambiguation(
                                    orcidDisambiguationSource: orcidFunding.DisambiguationSource,
                                    orcidDisambiguatedOrganizationIdentifier: orcidFunding.DisambiguatedOrganizationIdentifier);
                        }
                        else
                        {
                            /*
                             * Create new DimIdentifierlessData for organization name.
                             * That will change the primary key of FactFieldValue, which must be recreated.
                             */

                            // Make sure DimProfileOnlyFundingDecision does not reference DimOrganization
                            factFieldValuesProfileOnlyFundingDecision.DimProfileOnlyFundingDecision.DimOrganizationIdFunder = -1;

                            DimIdentifierlessDatum dimIdentifierlessDatum_funding_organization_name =
                                _organizationHandlerService.CreateIdentifierlessData_OrganizationName(
                                    nameFi: "",
                                    nameEn: orcidFunding.OrganizationName,
                                    nameSv: "",
                                    orcidDisambiguationSource: orcidFunding.DisambiguationSource,
                                    orcidDisambiguatedOrganizationIdentifier: orcidFunding.DisambiguatedOrganizationIdentifier);
                            _ttvContext.DimIdentifierlessData.Add(dimIdentifierlessDatum_funding_organization_name);

                            // Create new FactFieldValues for activity and delete old
                            FactFieldValue factFieldValuesDimProfileOnlyFundingDecisionNew = _userProfileService.GetEmptyFactFieldValue();
                            factFieldValuesDimProfileOnlyFundingDecisionNew.DimIdentifierlessData = dimIdentifierlessDatum_funding_organization_name;
                            factFieldValuesDimProfileOnlyFundingDecisionNew.DimUserProfile = factFieldValuesProfileOnlyFundingDecision.DimUserProfile;
                            factFieldValuesDimProfileOnlyFundingDecisionNew.DimFieldDisplaySettings = factFieldValuesProfileOnlyFundingDecision.DimFieldDisplaySettings;
                            factFieldValuesDimProfileOnlyFundingDecisionNew.DimRegisteredDataSourceId = factFieldValuesProfileOnlyFundingDecision.DimRegisteredDataSourceId;
                            factFieldValuesDimProfileOnlyFundingDecisionNew.DimProfileOnlyFundingDecision = factFieldValuesProfileOnlyFundingDecision.DimProfileOnlyFundingDecision;
                            factFieldValuesDimProfileOnlyFundingDecisionNew.DimPidIdOrcidPutCodeNavigation = factFieldValuesProfileOnlyFundingDecision.DimPidIdOrcidPutCodeNavigation;
                            factFieldValuesDimProfileOnlyFundingDecisionNew.Show = factFieldValuesProfileOnlyFundingDecision.Show;
                            factFieldValuesDimProfileOnlyFundingDecisionNew.PrimaryValue = factFieldValuesProfileOnlyFundingDecision.PrimaryValue;
                            factFieldValuesDimProfileOnlyFundingDecisionNew.Created = factFieldValuesProfileOnlyFundingDecision.Created;
                            factFieldValuesDimProfileOnlyFundingDecisionNew.Modified = factFieldValuesProfileOnlyFundingDecision.Modified;
                            factFieldValuesDimProfileOnlyFundingDecisionNew.SourceId = factFieldValuesProfileOnlyFundingDecision.SourceId;
                            factFieldValuesDimProfileOnlyFundingDecisionNew.SourceDescription = factFieldValuesProfileOnlyFundingDecision.SourceDescription;

                            _ttvContext.Add(factFieldValuesDimProfileOnlyFundingDecisionNew);
                            _ttvContext.FactFieldValues.Remove(factFieldValuesProfileOnlyFundingDecision);
                        }
                    }

                    dimProfileOnlyFundingDecision_existing.Modified = currentDateTime;
                    // Mark as processed
                    orcidImportHelper.dimProfileOnlyFundingDecisionIds.Add(factFieldValuesProfileOnlyFundingDecision.DimProfileOnlyFundingDecisionId);
                }
                else
                {
                    if (!fundingReferenceDataLoaded)
                    {
                        var fundingRefData = await _ttvContext.DimReferencedata
                            .Where(dr => dr.CodeScheme == Constants.ReferenceDataCodeSchemes.ORCID_FUNDING && (
                                dr.CodeValue == Constants.OrcidFundingType_To_ReferenceDataCodeValue.AWARD ||
                                dr.CodeValue == Constants.OrcidFundingType_To_ReferenceDataCodeValue.CONTRACT ||
                                dr.CodeValue == Constants.OrcidFundingType_To_ReferenceDataCodeValue.GRANT ||
                                dr.CodeValue == Constants.OrcidFundingType_To_ReferenceDataCodeValue.SALARY_AWARD))
                            .AsNoTracking()
                            .ToListAsync();
                        dimReferencedata_award = fundingRefData.FirstOrDefault(r => r.CodeValue == Constants.OrcidFundingType_To_ReferenceDataCodeValue.AWARD);
                        dimReferencedata_contract = fundingRefData.FirstOrDefault(r => r.CodeValue == Constants.OrcidFundingType_To_ReferenceDataCodeValue.CONTRACT);
                        dimReferencedata_grant = fundingRefData.FirstOrDefault(r => r.CodeValue == Constants.OrcidFundingType_To_ReferenceDataCodeValue.GRANT);
                        dimReferencedata_salaryAward = fundingRefData.FirstOrDefault(r => r.CodeValue == Constants.OrcidFundingType_To_ReferenceDataCodeValue.SALARY_AWARD);
                        fundingReferenceDataLoaded = true;
                    }

                    // Create new DimProfileOnlyFundingDecision
                    DimProfileOnlyFundingDecision dimProfileOnlyFundingDecision_new = _userProfileService.GetEmptyDimProfileOnlyFundingDecision();
                    dimProfileOnlyFundingDecision_new.NameEn = orcidFunding.Name;
                    dimProfileOnlyFundingDecision_new.DescriptionEn = orcidFunding.Description;
                    dimProfileOnlyFundingDecision_new.DimDateIdStartNavigation = fundingStartDate;
                    dimProfileOnlyFundingDecision_new.DimDateIdEndNavigation = fundingEndDate;
                    dimProfileOnlyFundingDecision_new.DimRegisteredDataSourceId = orcidRegisteredDataSourceId;
                    dimProfileOnlyFundingDecision_new.Created = currentDateTime;
                    dimProfileOnlyFundingDecision_new.SourceDescription = orcidFunding.Path;
                    // If organization was found, add relation
                    if (dimOrganization_id_funding != null && dimOrganization_id_funding > 0)
                    {
                        dimProfileOnlyFundingDecision_new.DimOrganizationIdFunder = (int)dimOrganization_id_funding;
                    }
                    // Add related DimWebLink
                    if (!string.IsNullOrWhiteSpace(orcidFunding.Url))
                    {
                        DimWebLink datasetWebLink = GetDimWebLink(
                            url: orcidFunding.Url,
                            currentDateTime: currentDateTime,
                            dimKnownPerson: dimUserProfile.DimKnownPerson,
                            dimProfileOnlyFundingDecision: dimProfileOnlyFundingDecision_new
                        );
                        _ttvContext.DimWebLinks.Add(datasetWebLink);
                        dimProfileOnlyFundingDecision_new.DimWebLinks.Add(datasetWebLink);
                    }
                    _ttvContext.DimProfileOnlyFundingDecisions.Add(dimProfileOnlyFundingDecision_new);

                    // Add funding's ORCID put code into DimPid
                    DimPid dimPidOrcidPutCodePublication = _userProfileService.GetEmptyDimPid();
                    dimPidOrcidPutCodePublication.PidContent = orcidFunding.PutCode.GetDbValue();
                    dimPidOrcidPutCodePublication.PidType = Constants.PidTypes.ORCID_PUT_CODE;
                    dimPidOrcidPutCodePublication.DimKnownPersonId = dimUserProfile.DimKnownPersonId;
                    dimPidOrcidPutCodePublication.SourceId = Constants.SourceIdentifiers.PROFILE_API;
                    _ttvContext.DimPids.Add(dimPidOrcidPutCodePublication);

                    // Create FactFieldValues for ORCID funding
                    factFieldValuesProfileOnlyFundingDecision = _userProfileService.GetEmptyFactFieldValue();
                    factFieldValuesProfileOnlyFundingDecision.DimUserProfile = dimUserProfile;
                    factFieldValuesProfileOnlyFundingDecision.DimFieldDisplaySettings = dimFieldDisplaySettingsOrcidFunding;
                    factFieldValuesProfileOnlyFundingDecision.DimRegisteredDataSourceId = orcidRegisteredDataSourceId;
                    factFieldValuesProfileOnlyFundingDecision.DimProfileOnlyFundingDecision = dimProfileOnlyFundingDecision_new;
                    factFieldValuesProfileOnlyFundingDecision.DimPidIdOrcidPutCodeNavigation = dimPidOrcidPutCodePublication;
                    SetOrcidTimestamps(factFieldValuesProfileOnlyFundingDecision, orcidFunding.CreatedDate, orcidFunding.LastModifiedDate, currentDateTime, isNew: true);
                    factFieldValuesProfileOnlyFundingDecision.Show = _userProfileService.SetFactFieldValuesShow(dimUserProfile, Constants.FieldIdentifiers.ACTIVITY_FUNDING_DECISION, logUserIdentification);

                    // Set correct DimReferenceDatum based on ORCID funding type
                    switch (orcidFunding.Type)
                    {
                        case Constants.OrcidFundingTypes.AWARD:
                            factFieldValuesProfileOnlyFundingDecision.DimReferencedataActorRoleId = dimReferencedata_award.Id;
                            break;
                        case Constants.OrcidFundingTypes.CONTRACT:
                            factFieldValuesProfileOnlyFundingDecision.DimReferencedataActorRoleId = dimReferencedata_contract.Id;
                            break;
                        case Constants.OrcidFundingTypes.GRANT:
                            factFieldValuesProfileOnlyFundingDecision.DimReferencedataActorRoleId = dimReferencedata_grant.Id;
                            break;
                        case Constants.OrcidFundingTypes.SALARY_AWARD:
                            factFieldValuesProfileOnlyFundingDecision.DimReferencedataActorRoleId = dimReferencedata_salaryAward.Id;
                            break;
                    }
                    _ttvContext.FactFieldValues.Add(factFieldValuesProfileOnlyFundingDecision);

                    // If organization was not found, add organization_name into DimIdentifierlessData
                    if (dimOrganization_id_funding == null || dimOrganization_id_funding == -1)
                    {
                        DimIdentifierlessDatum dimIdentifierlessData_oganizationName =
                            _organizationHandlerService.CreateIdentifierlessData_OrganizationName(
                                nameFi: "",
                                nameEn: orcidFunding.OrganizationName,
                                nameSv: "",
                                orcidDisambiguationSource: orcidFunding.DisambiguationSource,
                                orcidDisambiguatedOrganizationIdentifier: orcidFunding.DisambiguatedOrganizationIdentifier);
                        _ttvContext.DimIdentifierlessData.Add(dimIdentifierlessData_oganizationName);
                        factFieldValuesProfileOnlyFundingDecision.DimIdentifierlessData = dimIdentifierlessData_oganizationName;
                    }
                }
                statistics.TrackItem(factFieldValuesProfileOnlyFundingDecision);
            }
            _ttvContext.ChangeTracker.AutoDetectChangesEnabled = true;
            orcidFundings = null;



            // Get DimFieldDisplaySettings for research activity
            DimFieldDisplaySetting dimFieldDisplaySettingsResearchActivity =
                dimUserProfile.DimFieldDisplaySettings.FirstOrDefault(dfdsResearchActivity => dfdsResearchActivity.FieldIdentifier == Constants.FieldIdentifiers.ACTIVITY_RESEARCH_ACTIVITY);

            // Invited positions, distinctions, memberships and services => Research activity
            List<OrcidResearchActivity> orcidResearchActivities = new();
            try
            {
                orcidResearchActivities = _orcidJsonParserService.GetProfileOnlyResearchActivityItems(orcidRecordJson);
            }
            catch (Exception ex)
            {
                _logger.LogError(
                    LogContent.MESSAGE_TEMPLATE,
                    logUserIdentification,
                    new LogApiInfo(
                        action: LogContent.Action.ORCID_RECORD_PARSE,
                        state: LogContent.ActionState.IN_PROGRESS,
                        error: true,
                        message: ex.ToString()));
            }

            _ttvContext.ChangeTracker.AutoDetectChangesEnabled = false;
            List<OrcidResearchActivity> researchActivitiesToImport =
                orcidResearchActivities.Concat(orcidWorksResearchActivities).ToList();
            Dictionary<int, int> researchActivityPutCodeCounts = researchActivitiesToImport
                .Where(activity => activity.PutCode?.Value.HasValue == true)
                .GroupBy(activity => activity.PutCode.Value.Value)
                .ToDictionary(group => group.Key, group => group.Count());
            foreach (OrcidResearchActivity orcidResearchActivity in researchActivitiesToImport)
            {
                // Check if FactFieldValues contains entry, which points to ORCID put code value in DimProfileOnlyResearchActivity
                int? putCode = orcidResearchActivity.PutCode?.Value;
                string putCodeValue = putCode?.ToString() ?? string.Empty;
                List<FactFieldValue> matchingResearchActivities =
                    dimUserProfile.FactFieldValues.Where(ffv =>
                        ffv.DimFieldDisplaySettings == dimFieldDisplaySettingsResearchActivity &&
                        ffv.DimPidIdOrcidPutCode > 0 &&
                        ffv.DimPidIdOrcidPutCodeNavigation.PidContent == putCodeValue).ToList();
                FactFieldValue factFieldValuesDimProfileOnlyResearchActivity = matchingResearchActivities.FirstOrDefault();

                if (factFieldValuesDimProfileOnlyResearchActivity != null &&
                    putCode > 0 &&
                    researchActivityPutCodeCounts[putCode.Value] == 1 &&
                    matchingResearchActivities.Count == 1 &&
                    IsOrcidTimestampUnchanged(factFieldValuesDimProfileOnlyResearchActivity, orcidResearchActivity.LastModifiedDate))
                {
                    orcidImportHelper.dimProfileOnlyResearchActivityIds.Add(
                        factFieldValuesDimProfileOnlyResearchActivity.DimProfileOnlyResearchActivityId);
                    statistics.TrackItem(factFieldValuesDimProfileOnlyResearchActivity);
                    continue;
                }

                // Search organization identifier from DimPid based on ORCID's disambiguated-organization-identifier data.
                int? dimOrganization_id_research_activity = await _organizationHandlerService.FindOrganizationIdByOrcidDisambiguationIdentifier(
                        orcidDisambiguatedOrganizationIdentifier: orcidResearchActivity.DisambiguatedOrganizationIdentifier,
                        orcidDisambiguationSource: orcidResearchActivity.DisambiguationSource
                    );

                // Start date
                DimDate researchActivityStartDate = await _ttvContext.DimDates
                    .FirstOrDefaultAsync(dd => dd.Year == orcidResearchActivity.StartDate.Year && dd.Month == orcidResearchActivity.StartDate.Month && dd.Day == orcidResearchActivity.StartDate.Day);

                // End date
                DimDate researchActivityEndDate = await _ttvContext.DimDates
                    .FirstOrDefaultAsync(dd => dd.Year == orcidResearchActivity.EndDate.Year && dd.Month == orcidResearchActivity.EndDate.Month && dd.Day == orcidResearchActivity.EndDate.Day);

                if (factFieldValuesDimProfileOnlyResearchActivity != null)
                {
                    SetOrcidTimestamps(factFieldValuesDimProfileOnlyResearchActivity, orcidResearchActivity.CreatedDate, orcidResearchActivity.LastModifiedDate, currentDateTime);
                    // Update existing DimProfileOnlyResearchActivity
                    DimProfileOnlyResearchActivity dimProfileOnlyResearchActivity_existing = factFieldValuesDimProfileOnlyResearchActivity.DimProfileOnlyResearchActivity;
                    dimProfileOnlyResearchActivity_existing.DimDateIdStartNavigation = researchActivityStartDate;
                    dimProfileOnlyResearchActivity_existing.DimDateIdEndNavigation = researchActivityEndDate;
                    dimProfileOnlyResearchActivity_existing.NameEn = orcidResearchActivity.Name;
                    // Related DimWebLink
                    if (!string.IsNullOrWhiteSpace(orcidResearchActivity.Url))
                    {
                        // URL exists, add or update DimWebLink
                        if (dimProfileOnlyResearchActivity_existing.DimWebLinks.Count() == 0)
                        {
                            // Add DimWebLink
                            DimWebLink researchActivityWebLink = GetDimWebLink(
                                url: orcidResearchActivity.Url,
                                currentDateTime: currentDateTime,
                                dimKnownPerson: dimUserProfile.DimKnownPerson,
                                dimProfileOnlyResearchActivity: dimProfileOnlyResearchActivity_existing
                            );
                            _ttvContext.DimWebLinks.Add(researchActivityWebLink);
                            dimProfileOnlyResearchActivity_existing.DimWebLinks.Add(researchActivityWebLink);
                        }
                        else
                        {
                            // Update DimWebLink
                            DimWebLink researchActivityWebLink = dimProfileOnlyResearchActivity_existing.DimWebLinks.First();
                            researchActivityWebLink.Url = TruncateUrl(orcidResearchActivity.Url);
                            researchActivityWebLink.Modified = currentDateTime;
                        }
                    }
                    else
                    {
                        // URL does not exist, delete DimWebLink
                        if (dimProfileOnlyResearchActivity_existing.DimWebLinks.Count() > 0)
                        {
                            _ttvContext.DimWebLinks.Remove(dimProfileOnlyResearchActivity_existing.DimWebLinks.First());
                        }
                    }

                    /*
                     * Update organization relation or identifierless data for existing activity.
                     */
                    if (dimOrganization_id_research_activity != null && dimOrganization_id_research_activity > 0)
                    {
                        /*
                         * Activity relates directly to DimOrganization.
                         */
                        dimProfileOnlyResearchActivity_existing.DimOrganizationId = (int)dimOrganization_id_research_activity;

                        /*
                         * When activity has related DimOrganization, possibly existing DimIdentifierlessData of type organization_name must be removed.
                         * That will change the primary key of FactFieldValue, which must be recreated.
                         */
                        if (factFieldValuesDimProfileOnlyResearchActivity.DimIdentifierlessDataId != -1 && factFieldValuesDimProfileOnlyResearchActivity.DimIdentifierlessData.Type == Constants.IdentifierlessDataTypes.ORGANIZATION_NAME)
                        {
                            // Create new FactFieldValues for activity and delete old
                            FactFieldValue factFieldValuesDimProfileOnlyResearchActivityNew = _userProfileService.GetEmptyFactFieldValue();
                            factFieldValuesDimProfileOnlyResearchActivityNew.DimIdentifierlessDataId = -1;
                            factFieldValuesDimProfileOnlyResearchActivityNew.DimUserProfile = factFieldValuesDimProfileOnlyResearchActivity.DimUserProfile;
                            factFieldValuesDimProfileOnlyResearchActivityNew.DimFieldDisplaySettings = factFieldValuesDimProfileOnlyResearchActivity.DimFieldDisplaySettings;
                            factFieldValuesDimProfileOnlyResearchActivityNew.DimRegisteredDataSourceId = factFieldValuesDimProfileOnlyResearchActivity.DimRegisteredDataSourceId;
                            factFieldValuesDimProfileOnlyResearchActivityNew.DimProfileOnlyResearchActivity = factFieldValuesDimProfileOnlyResearchActivity.DimProfileOnlyResearchActivity;
                            factFieldValuesDimProfileOnlyResearchActivityNew.DimPidIdOrcidPutCodeNavigation = factFieldValuesDimProfileOnlyResearchActivity.DimPidIdOrcidPutCodeNavigation;
                            factFieldValuesDimProfileOnlyResearchActivityNew.Show = factFieldValuesDimProfileOnlyResearchActivity.Show;
                            factFieldValuesDimProfileOnlyResearchActivityNew.PrimaryValue = factFieldValuesDimProfileOnlyResearchActivity.PrimaryValue;
                            factFieldValuesDimProfileOnlyResearchActivityNew.Created = factFieldValuesDimProfileOnlyResearchActivity.Created;
                            factFieldValuesDimProfileOnlyResearchActivityNew.Modified = factFieldValuesDimProfileOnlyResearchActivity.Modified;
                            factFieldValuesDimProfileOnlyResearchActivityNew.SourceId = factFieldValuesDimProfileOnlyResearchActivity.SourceId;
                            factFieldValuesDimProfileOnlyResearchActivityNew.SourceDescription = factFieldValuesDimProfileOnlyResearchActivity.SourceDescription;
                            _ttvContext.Add(factFieldValuesDimProfileOnlyResearchActivityNew);
                            _ttvContext.FactFieldValues.Remove(factFieldValuesDimProfileOnlyResearchActivity);
                            _ttvContext.DimIdentifierlessData.Remove(factFieldValuesDimProfileOnlyResearchActivity.DimIdentifierlessData);
                        }
                    }
                    else
                    {
                        /*
                         * Activity does not relate directly to any DimOrganization.
                         * Update or create relation to DimIdentifierlessData via FactFieldValues.
                         */
                        if (factFieldValuesDimProfileOnlyResearchActivity.DimIdentifierlessDataId != -1 && factFieldValuesDimProfileOnlyResearchActivity.DimIdentifierlessData.Type == Constants.IdentifierlessDataTypes.ORGANIZATION_NAME)
                        {
                            /*
                             * Update organization name in existing DimIdentifierlessData.
                             */
                            factFieldValuesDimProfileOnlyResearchActivity.DimIdentifierlessData.ValueEn = orcidResearchActivity.OrganizationName;
                            factFieldValuesDimProfileOnlyResearchActivity.DimIdentifierlessData.UnlinkedIdentifier =
                                _organizationHandlerService.GetUnlinkedIdentifierFromOrcidDisambiguation(
                                    orcidDisambiguationSource: orcidResearchActivity.DisambiguationSource,
                                    orcidDisambiguatedOrganizationIdentifier: orcidResearchActivity.DisambiguatedOrganizationIdentifier);
                        }
                        else
                        {
                            /*
                              * Create new DimIdentifierlessData for organization name.
                              * That will change the primary key of FactFieldValue, which must be recreated.
                              */

                            // Make sure DimProfileOnlyResearchActivity does not reference DimOrganization
                            factFieldValuesDimProfileOnlyResearchActivity.DimProfileOnlyResearchActivity.DimOrganizationId = -1;

                            DimIdentifierlessDatum dimIdentifierlessDatum_research_activity_organization_name =
                                _organizationHandlerService.CreateIdentifierlessData_OrganizationName(
                                    nameFi: "",
                                    nameEn: orcidResearchActivity.OrganizationName,
                                    nameSv: "",
                                    orcidDisambiguationSource: orcidResearchActivity.DisambiguationSource,
                                    orcidDisambiguatedOrganizationIdentifier: orcidResearchActivity.DisambiguatedOrganizationIdentifier);
                            _ttvContext.DimIdentifierlessData.Add(dimIdentifierlessDatum_research_activity_organization_name);

                            // Create new FactFieldValues for activity and delete old
                            FactFieldValue factFieldValuesDimProfileOnlyResearchActivityNew = _userProfileService.GetEmptyFactFieldValue();
                            factFieldValuesDimProfileOnlyResearchActivityNew.DimIdentifierlessData = dimIdentifierlessDatum_research_activity_organization_name;
                            factFieldValuesDimProfileOnlyResearchActivityNew.DimUserProfile = factFieldValuesDimProfileOnlyResearchActivity.DimUserProfile;
                            factFieldValuesDimProfileOnlyResearchActivityNew.DimFieldDisplaySettings = factFieldValuesDimProfileOnlyResearchActivity.DimFieldDisplaySettings;
                            factFieldValuesDimProfileOnlyResearchActivityNew.DimRegisteredDataSourceId = factFieldValuesDimProfileOnlyResearchActivity.DimRegisteredDataSourceId;
                            factFieldValuesDimProfileOnlyResearchActivityNew.DimProfileOnlyResearchActivity = factFieldValuesDimProfileOnlyResearchActivity.DimProfileOnlyResearchActivity;
                            factFieldValuesDimProfileOnlyResearchActivityNew.DimPidIdOrcidPutCodeNavigation = factFieldValuesDimProfileOnlyResearchActivity.DimPidIdOrcidPutCodeNavigation;
                            factFieldValuesDimProfileOnlyResearchActivityNew.Show = factFieldValuesDimProfileOnlyResearchActivity.Show;
                            factFieldValuesDimProfileOnlyResearchActivityNew.PrimaryValue = factFieldValuesDimProfileOnlyResearchActivity.PrimaryValue;
                            factFieldValuesDimProfileOnlyResearchActivityNew.Created = factFieldValuesDimProfileOnlyResearchActivity.Created;
                            factFieldValuesDimProfileOnlyResearchActivityNew.Modified = factFieldValuesDimProfileOnlyResearchActivity.Modified;
                            factFieldValuesDimProfileOnlyResearchActivityNew.SourceId = factFieldValuesDimProfileOnlyResearchActivity.SourceId;
                            factFieldValuesDimProfileOnlyResearchActivityNew.SourceDescription = factFieldValuesDimProfileOnlyResearchActivity.SourceDescription;

                            _ttvContext.Add(factFieldValuesDimProfileOnlyResearchActivityNew);
                            _ttvContext.FactFieldValues.Remove(factFieldValuesDimProfileOnlyResearchActivity);
                        }
                    }

                    dimProfileOnlyResearchActivity_existing.Modified = currentDateTime;
                    // Mark as processed
                    orcidImportHelper.dimProfileOnlyResearchActivityIds.Add(factFieldValuesDimProfileOnlyResearchActivity.DimProfileOnlyResearchActivityId);
                }
                else
                {
                    // Create new DimProfileOnlyResearchActivity
                    DimProfileOnlyResearchActivity dimProfileOnlyResearchActivity_new = _userProfileService.GetEmptyDimProfileOnlyResearchActivity();
                    dimProfileOnlyResearchActivity_new.SourceId = Constants.SourceIdentifiers.PROFILE_API;
                    dimProfileOnlyResearchActivity_new.DimRegisteredDataSourceId = orcidRegisteredDataSourceId;
                    dimProfileOnlyResearchActivity_new.NameEn = orcidResearchActivity.Name;
                    dimProfileOnlyResearchActivity_new.OrcidWorkType = orcidResearchActivity.WorkType;
                    dimProfileOnlyResearchActivity_new.DimDateIdStartNavigation = researchActivityStartDate;
                    dimProfileOnlyResearchActivity_new.DimDateIdEndNavigation = researchActivityEndDate;
                    dimProfileOnlyResearchActivity_new.Created = currentDateTime;
                    // If organization was found, add relation
                    if (dimOrganization_id_research_activity != null && dimOrganization_id_research_activity > 0)
                    {
                        dimProfileOnlyResearchActivity_new.DimOrganizationId = (int)dimOrganization_id_research_activity;
                    }
                    // Add related DimWebLink
                    if (!string.IsNullOrWhiteSpace(orcidResearchActivity.Url))
                    {
                        DimWebLink researchActivityWebLink = GetDimWebLink(
                            url: orcidResearchActivity.Url,
                            currentDateTime: currentDateTime,
                            dimKnownPerson: dimUserProfile.DimKnownPerson,
                            dimProfileOnlyResearchActivity: dimProfileOnlyResearchActivity_new
                        );
                        _ttvContext.DimWebLinks.Add(researchActivityWebLink);
                        dimProfileOnlyResearchActivity_new.DimWebLinks.Add(researchActivityWebLink);
                    }
                    _ttvContext.DimProfileOnlyResearchActivities.Add(dimProfileOnlyResearchActivity_new);

                    // Add research activity's ORCID put code into DimPid
                    DimPid dimPidOrcidPutCodeResearchActivity = _userProfileService.GetEmptyDimPid();
                    dimPidOrcidPutCodeResearchActivity.PidContent = orcidResearchActivity.PutCode.GetDbValue();
                    dimPidOrcidPutCodeResearchActivity.PidType = Constants.PidTypes.ORCID_PUT_CODE;
                    dimPidOrcidPutCodeResearchActivity.DimKnownPersonId = dimUserProfile.DimKnownPersonId;
                    dimPidOrcidPutCodeResearchActivity.SourceId = Constants.SourceIdentifiers.PROFILE_API;
                    _ttvContext.DimPids.Add(dimPidOrcidPutCodeResearchActivity);

                    // Create FactFieldValues for research activity
                    factFieldValuesDimProfileOnlyResearchActivity = _userProfileService.GetEmptyFactFieldValue();
                    factFieldValuesDimProfileOnlyResearchActivity.DimUserProfile = dimUserProfile;
                    factFieldValuesDimProfileOnlyResearchActivity.DimFieldDisplaySettings = dimFieldDisplaySettingsResearchActivity;
                    factFieldValuesDimProfileOnlyResearchActivity.DimRegisteredDataSourceId = orcidRegisteredDataSourceId;
                    factFieldValuesDimProfileOnlyResearchActivity.DimProfileOnlyResearchActivity = dimProfileOnlyResearchActivity_new;
                    factFieldValuesDimProfileOnlyResearchActivity.DimPidIdOrcidPutCodeNavigation = dimPidOrcidPutCodeResearchActivity;
                    SetOrcidTimestamps(factFieldValuesDimProfileOnlyResearchActivity, orcidResearchActivity.CreatedDate, orcidResearchActivity.LastModifiedDate, currentDateTime, isNew: true);
                    factFieldValuesDimProfileOnlyResearchActivity.Show = _userProfileService.SetFactFieldValuesShow(dimUserProfile, Constants.FieldIdentifiers.ACTIVITY_RESEARCH_ACTIVITY, logUserIdentification);
                    // Set correct DimReferenceDatum based on ORCID activity type
                    DimReferencedatum dimReferencedata = await _ttvContext.DimReferencedata.Where(
                            dr => dr.CodeScheme == Constants.ReferenceDataCodeSchemes.ORCID_RESEARCH_ACTIVITY &&
                            dr.CodeValue == orcidResearchActivity.DimReferencedataCodeValue).AsNoTracking().FirstOrDefaultAsync();
                    factFieldValuesDimProfileOnlyResearchActivity.DimReferencedataActorRoleId = dimReferencedata.Id;
                    _ttvContext.FactFieldValues.Add(factFieldValuesDimProfileOnlyResearchActivity);

                    // If organization was not found, add organization_name into DimIdentifierlessData
                    if (dimOrganization_id_research_activity == null || dimOrganization_id_research_activity == -1)
                    {
                        DimIdentifierlessDatum dimIdentifierlessData_oganizationName =
                            _organizationHandlerService.CreateIdentifierlessData_OrganizationName(
                                nameFi: "",
                                nameEn: orcidResearchActivity.OrganizationName,
                                nameSv: "",
                                orcidDisambiguationSource: orcidResearchActivity.DisambiguationSource,
                                orcidDisambiguatedOrganizationIdentifier: orcidResearchActivity.DisambiguatedOrganizationIdentifier);
                        _ttvContext.DimIdentifierlessData.Add(dimIdentifierlessData_oganizationName);
                        factFieldValuesDimProfileOnlyResearchActivity.DimIdentifierlessData = dimIdentifierlessData_oganizationName;
                    }
                }

                /*
                 * Research activity department name handling
                 */
                if (!string.IsNullOrWhiteSpace(orcidResearchActivity.DepartmentName))
                {
                    _organizationHandlerService.DepartmentNameHandling(
                        ffv: factFieldValuesDimProfileOnlyResearchActivity,
                        departmentNameFi: "",
                        departmentNameEn: orcidResearchActivity.DepartmentName,
                        departmentNameSv: "");
                }
                statistics.TrackItem(factFieldValuesDimProfileOnlyResearchActivity);
            }
            _ttvContext.ChangeTracker.AutoDetectChangesEnabled = true;
            orcidResearchActivities = null;


            try
            {
                _ttvContext.ChangeTracker.AutoDetectChangesEnabled = false;

                // Remove educations, which user has deleted in ORCID
                List<FactFieldValue> removableFfvEducations =
                    dimUserProfile.FactFieldValues.Where(ffv =>
                        ffv.DimRegisteredDataSourceId == orcidRegisteredDataSourceId &&
                        ffv.DimEducationId > 0 &&
                        !orcidImportHelper.dimEducationIds.Contains(ffv.DimEducationId)).ToList();
                foreach (FactFieldValue removableFfvEducation in removableFfvEducations.Distinct())
                {
                    _ttvContext.FactFieldValues.Remove(removableFfvEducation);
                    _ttvContext.DimEducations.Remove(removableFfvEducation.DimEducation);
                    if (removableFfvEducation.DimPidIdOrcidPutCode > 0)
                    {
                        _ttvContext.DimPids.Remove(removableFfvEducation.DimPidIdOrcidPutCodeNavigation);
                    }
                }

                // Remove affiliations, which user has deleted in ORCID
                List<FactFieldValue> removableFfvAffiliations =
                    dimUserProfile.FactFieldValues.Where(ffv =>
                        ffv.DimRegisteredDataSourceId == orcidRegisteredDataSourceId &&
                        ffv.DimAffiliationId > 0 &&
                        !orcidImportHelper.dimAffiliationIds.Contains(ffv.DimAffiliationId)).ToList();
                foreach (FactFieldValue removableFfvAffiliation in removableFfvAffiliations.Distinct())
                {
                    _ttvContext.FactFieldValues.Remove(removableFfvAffiliation);
                    _ttvContext.DimAffiliations.Remove(removableFfvAffiliation.DimAffiliation);
                    if (removableFfvAffiliation.DimPidIdOrcidPutCode > 0)
                    {
                        _ttvContext.DimPids.Remove(removableFfvAffiliation.DimPidIdOrcidPutCodeNavigation);
                    }
                    // Affiliation organization can be stored in DimIdentifierlessData
                    if (removableFfvAffiliation.DimIdentifierlessDataId > 0)
                    {
                        // DimIdentifierlessData can have child entity
                        _ttvContext.DimIdentifierlessData.RemoveRange(removableFfvAffiliation.DimIdentifierlessData.InverseDimIdentifierlessData);
                        _ttvContext.DimIdentifierlessData.Remove(removableFfvAffiliation.DimIdentifierlessData);
                    }
                }

                // Remove research activities, which user has deleted in ORCID
                List<FactFieldValue> removableFfvResearchActivities =
                    dimUserProfile.FactFieldValues.Where(ffv =>
                        ffv.DimRegisteredDataSourceId == orcidRegisteredDataSourceId &&
                        ffv.DimProfileOnlyResearchActivityId > 0 &&
                        !orcidImportHelper.dimProfileOnlyResearchActivityIds.Contains(ffv.DimProfileOnlyResearchActivityId)).ToList();
                foreach (FactFieldValue removableFfvResearchActivity in removableFfvResearchActivities.Distinct())
                {
                    _ttvContext.FactFieldValues.Remove(removableFfvResearchActivity);
                    _ttvContext.DimProfileOnlyResearchActivities.Remove(removableFfvResearchActivity.DimProfileOnlyResearchActivity);
                    _ttvContext.DimWebLinks.RemoveRange(removableFfvResearchActivity.DimProfileOnlyResearchActivity.DimWebLinks);
                    if (removableFfvResearchActivity.DimPidIdOrcidPutCode > 0)
                    {
                        _ttvContext.DimPids.Remove(removableFfvResearchActivity.DimPidIdOrcidPutCodeNavigation);
                    }
                }

                // Remove fundings, which user has deleted in ORCID
                List<FactFieldValue> removableFfvFundings =
                    dimUserProfile.FactFieldValues.Where(ffv =>
                        ffv.DimRegisteredDataSourceId == orcidRegisteredDataSourceId &&
                        ffv.DimProfileOnlyFundingDecisionId > 0 &&
                        !orcidImportHelper.dimProfileOnlyFundingDecisionIds.Contains(ffv.DimProfileOnlyFundingDecisionId)).ToList();
                foreach (FactFieldValue removableFfvFunding in removableFfvFundings.Distinct())
                {
                    _ttvContext.FactFieldValues.Remove(removableFfvFunding);
                    _ttvContext.DimProfileOnlyFundingDecisions.Remove(removableFfvFunding.DimProfileOnlyFundingDecision);
                    _ttvContext.DimWebLinks.RemoveRange(removableFfvFunding.DimProfileOnlyFundingDecision.DimWebLinks);
                    if (removableFfvFunding.DimPidIdOrcidPutCode > 0)
                    {
                        _ttvContext.DimPids.Remove(removableFfvFunding.DimPidIdOrcidPutCodeNavigation);
                    }
                    // Funding organization can be stored in DimIdentifierlessData
                    if (removableFfvFunding.DimIdentifierlessDataId > 0)
                    {
                        // DimIdentifierlessData can have child entity
                        _ttvContext.DimIdentifierlessData.RemoveRange(removableFfvFunding.DimIdentifierlessData.InverseDimIdentifierlessData);
                        _ttvContext.DimIdentifierlessData.Remove(removableFfvFunding.DimIdentifierlessData);
                    }
                }
            }
            finally
            {
                _ttvContext.ChangeTracker.AutoDetectChangesEnabled = true;
            }

            statistics.CaptureChanges(_ttvContext);
            await _ttvContext.SaveChangesAsync();
        }



        private sealed record OrcidWorkIndexEntry(int ProfileOnlyId, int DimFieldDisplaySettingsId, int DimPidIdOrcidPutCode, string PutCode, DateTime? Modified);

        /*
         * Import ORCID works (publications and datasets) into user profile in batches.
         *
         * A large ORCID record can contain thousands of works, and loading and saving them all at once can time out.
         * For each work type, a lightweight index of existing works (put code and timestamp, no related entities) is
         * loaded first. Works whose ORCID timestamp is unchanged are skipped without loading them. The remaining works
         * are loaded, imported and saved in batches of WorksBatchSize. Removals are decided only after all ORCID works
         * have been processed, so data is never removed based on a partial set of works.
         */
        private async Task ImportOrcidWorksSection(
            int userprofileId,
            OrcidWorks orcidWorks,
            int orcidRegisteredDataSourceId,
            DateTime currentDateTime,
            LogUserIdentification logUserIdentification,
            OrcidImportStatistics statistics)
        {
            OrcidImportHelper orcidImportHelper = new();

            // Works => Publication
            List<OrcidWorkIndexEntry> publicationIndex = await _ttvContext.FactFieldValues.AsNoTracking()
                .TagWith($"Get ORCID publication index, dim_user_profile.id={userprofileId}")
                .Where(ffv => ffv.DimUserProfileId == userprofileId &&
                    ffv.DimRegisteredDataSourceId == orcidRegisteredDataSourceId &&
                    ffv.DimProfileOnlyPublicationId > 0)
                .Select(ffv => new OrcidWorkIndexEntry(
                    ffv.DimProfileOnlyPublicationId,
                    ffv.DimFieldDisplaySettingsId,
                    ffv.DimPidIdOrcidPutCode,
                    ffv.DimPidIdOrcidPutCodeNavigation.PidContent,
                    ffv.Modified))
                .ToListAsync();
            await ImportOrcidWorksInBatches(
                userprofileId,
                orcidWorks.Publications,
                getPutCode: publication => publication.PutCode?.Value,
                getLastModifiedDate: publication => publication.LastModifiedDate,
                index: publicationIndex,
                fieldIdentifier: Constants.FieldIdentifiers.ACTIVITY_PUBLICATION_PROFILE_ONLY,
                processedIds: orcidImportHelper.dimProfileOnlyPublicationIds,
                loadUserProfile: ids => GetUserProfileWithOrcidPublications(userprofileId, orcidRegisteredDataSourceId, ids),
                importItem: (dimUserProfile, publication, putCodeCounts) => ImportOrcidPublication(
                    dimUserProfile, publication, putCodeCounts, orcidImportHelper, orcidRegisteredDataSourceId, currentDateTime, logUserIdentification, statistics),
                removeItem: removableFfvPublication =>
                {
                    _ttvContext.FactFieldValues.Remove(removableFfvPublication);
                    _ttvContext.DimProfileOnlyPublications.Remove(removableFfvPublication.DimProfileOnlyPublication);
                    if (removableFfvPublication.DimPidIdOrcidPutCode > 0)
                    {
                        _ttvContext.DimPids.Remove(removableFfvPublication.DimPidIdOrcidPutCodeNavigation);
                    }
                },
                statistics);
            orcidWorks.Publications.Clear(); // Free up memory
            orcidWorks.Publications.TrimExcess();

            // Works => Dataset
            List<OrcidWorkIndexEntry> datasetIndex = await _ttvContext.FactFieldValues.AsNoTracking()
                .TagWith($"Get ORCID dataset index, dim_user_profile.id={userprofileId}")
                .Where(ffv => ffv.DimUserProfileId == userprofileId &&
                    ffv.DimRegisteredDataSourceId == orcidRegisteredDataSourceId &&
                    ffv.DimProfileOnlyDatasetId > 0)
                .Select(ffv => new OrcidWorkIndexEntry(
                    ffv.DimProfileOnlyDatasetId,
                    ffv.DimFieldDisplaySettingsId,
                    ffv.DimPidIdOrcidPutCode,
                    ffv.DimPidIdOrcidPutCodeNavigation.PidContent,
                    ffv.Modified))
                .ToListAsync();
            await ImportOrcidWorksInBatches(
                userprofileId,
                orcidWorks.Datasets,
                getPutCode: dataset => dataset.PutCode?.Value,
                getLastModifiedDate: dataset => dataset.LastModifiedDate,
                index: datasetIndex,
                fieldIdentifier: Constants.FieldIdentifiers.ACTIVITY_RESEARCH_DATASET,
                processedIds: orcidImportHelper.dimProfileOnlyDatasetIds,
                loadUserProfile: ids => GetUserProfileWithOrcidDatasets(userprofileId, orcidRegisteredDataSourceId, ids),
                importItem: (dimUserProfile, dataset, putCodeCounts) => ImportOrcidDataset(
                    dimUserProfile, dataset, putCodeCounts, orcidImportHelper, orcidRegisteredDataSourceId, currentDateTime, logUserIdentification, statistics),
                removeItem: removableFfvDataset =>
                {
                    _ttvContext.FactFieldValues.Remove(removableFfvDataset);
                    _ttvContext.DimProfileOnlyDatasets.Remove(removableFfvDataset.DimProfileOnlyDataset);
                    _ttvContext.DimWebLinks.RemoveRange(removableFfvDataset.DimProfileOnlyDataset.DimWebLinks);
                    if (removableFfvDataset.DimPidIdOrcidPutCode > 0)
                    {
                        _ttvContext.DimPids.Remove(removableFfvDataset.DimPidIdOrcidPutCodeNavigation);
                    }
                },
                statistics);
            orcidWorks.Datasets.Clear(); // Free up memory
            orcidWorks.Datasets.TrimExcess();
        }

        /*
         * Import one type of ORCID works in batches. Each batch loads only the existing facts matching the batch's
         * put codes, imports the batch, saves and clears the change tracker.
         */
        private async Task ImportOrcidWorksInBatches<T>(
            int userprofileId,
            List<T> orcidItems,
            Func<T, int?> getPutCode,
            Func<T, DateTime?> getLastModifiedDate,
            List<OrcidWorkIndexEntry> index,
            int fieldIdentifier,
            List<int> processedIds,
            Func<List<int>, Task<DimUserProfile>> loadUserProfile,
            Action<DimUserProfile, T, Dictionary<int, int>> importItem,
            Action<FactFieldValue> removeItem,
            OrcidImportStatistics statistics)
        {
            int dimFieldDisplaySettingsId = await _ttvContext.DimFieldDisplaySettings.AsNoTracking()
                .Where(dfds => dfds.DimUserProfileId == userprofileId && dfds.FieldIdentifier == fieldIdentifier)
                .Select(dfds => dfds.Id)
                .FirstOrDefaultAsync();
            Dictionary<int, int> putCodeCounts = orcidItems
                .Select(getPutCode)
                .Where(putCode => putCode.HasValue)
                .GroupBy(putCode => putCode.Value)
                .ToDictionary(group => group.Key, group => group.Count());
            // Same matching criteria as in the item import: field display setting and ORCID put code.
            ILookup<string, OrcidWorkIndexEntry> indexByPutCode = index
                .Where(entry => entry.DimFieldDisplaySettingsId == dimFieldDisplaySettingsId && entry.DimPidIdOrcidPutCode > 0)
                .ToLookup(entry => entry.PutCode);

            HashSet<int> processed = new();
            List<T> itemsToImport = new();
            foreach (T item in orcidItems)
            {
                int? putCode = getPutCode(item);
                List<OrcidWorkIndexEntry> matches = indexByPutCode[putCode?.ToString() ?? string.Empty].ToList();
                if (putCode > 0 &&
                    putCodeCounts[putCode.Value] == 1 &&
                    matches.Count == 1 &&
                    IsOrcidTimestampUnchanged(matches[0].Modified, getLastModifiedDate(item)))
                {
                    processed.Add(matches[0].ProfileOnlyId);
                    statistics.TrackUnchangedItem();
                    continue;
                }
                itemsToImport.Add(item);
            }

            // Items with the same put code are kept in the same batch.
            foreach (IGrouping<string, T>[] batch in itemsToImport
                .GroupBy(item => getPutCode(item)?.ToString() ?? string.Empty)
                .Chunk(WorksBatchSize))
            {
                List<int> ids = batch
                    .SelectMany(group => indexByPutCode[group.Key])
                    .Select(entry => entry.ProfileOnlyId)
                    .Distinct()
                    .ToList();
                DimUserProfile dimUserProfile = await loadUserProfile(ids);
                _ttvContext.ChangeTracker.AutoDetectChangesEnabled = false;
                try
                {
                    foreach (T item in batch.SelectMany(group => group))
                    {
                        importItem(dimUserProfile, item, putCodeCounts);
                    }
                }
                finally
                {
                    _ttvContext.ChangeTracker.AutoDetectChangesEnabled = true;
                }
                await SaveOrcidWorksBatch(statistics);
            }

            // Remove works, which user has deleted in ORCID
            processed.UnionWith(processedIds);
            List<int> removableIds = index
                .Select(entry => entry.ProfileOnlyId)
                .Where(id => !processed.Contains(id))
                .Distinct()
                .ToList();
            foreach (int[] batch in removableIds.Chunk(WorksBatchSize))
            {
                DimUserProfile dimUserProfile = await loadUserProfile(batch.ToList());
                _ttvContext.ChangeTracker.AutoDetectChangesEnabled = false;
                try
                {
                    foreach (FactFieldValue removableFfv in dimUserProfile.FactFieldValues.ToList())
                    {
                        removeItem(removableFfv);
                    }
                }
                finally
                {
                    _ttvContext.ChangeTracker.AutoDetectChangesEnabled = true;
                }
                await SaveOrcidWorksBatch(statistics);
            }
        }

        private async Task SaveOrcidWorksBatch(OrcidImportStatistics statistics)
        {
            statistics.CaptureChanges(_ttvContext);
            await _ttvContext.SaveChangesAsync();
            _ttvContext.ChangeTracker.Clear();
        }

        /*
         * Load user profile with the given ORCID publication facts.
         */
        private Task<DimUserProfile> GetUserProfileWithOrcidPublications(int userprofileId, int orcidRegisteredDataSourceId, List<int> dimProfileOnlyPublicationIds)
        {
            string queryTag = $"Insert ORCID publications, dim_user_profile.id={userprofileId}";
            return _ttvContext.DimUserProfiles.TagWith(queryTag).Where(dup => dup.Id == userprofileId)
                .Include(dup => dup.DimFieldDisplaySettings)
                .Include(dup => dup.DimKnownPerson)
                .Include(dup => dup.FactFieldValues.Where(ffv => ffv.DimRegisteredDataSourceId == orcidRegisteredDataSourceId &&
                    dimProfileOnlyPublicationIds.Contains(ffv.DimProfileOnlyPublicationId)))
                    .ThenInclude(ffv => ffv.DimPidIdOrcidPutCodeNavigation)
                .Include(dup => dup.FactFieldValues)
                    .ThenInclude(ffv => ffv.DimProfileOnlyPublication)
                .FirstOrDefaultAsync();
        }

        /*
         * Load user profile with the given ORCID dataset facts.
         */
        private Task<DimUserProfile> GetUserProfileWithOrcidDatasets(int userprofileId, int orcidRegisteredDataSourceId, List<int> dimProfileOnlyDatasetIds)
        {
            string queryTag = $"Insert ORCID datasets, dim_user_profile.id={userprofileId}";
            return _ttvContext.DimUserProfiles.TagWith(queryTag).Where(dup => dup.Id == userprofileId)
                .Include(dup => dup.DimFieldDisplaySettings)
                .Include(dup => dup.DimKnownPerson)
                .Include(dup => dup.FactFieldValues.Where(ffv => ffv.DimRegisteredDataSourceId == orcidRegisteredDataSourceId &&
                    dimProfileOnlyDatasetIds.Contains(ffv.DimProfileOnlyDatasetId)))
                    .ThenInclude(ffv => ffv.DimPidIdOrcidPutCodeNavigation)
                .Include(dup => dup.FactFieldValues)
                    .ThenInclude(ffv => ffv.DimProfileOnlyDataset)
                        .ThenInclude(ds => ds.DimWebLinks)
                .FirstOrDefaultAsync();
        }

        private void ImportOrcidPublication(
            DimUserProfile dimUserProfile,
            OrcidPublication orcidPublication,
            Dictionary<int, int> publicationPutCodeCounts,
            OrcidImportHelper orcidImportHelper,
            int orcidRegisteredDataSourceId,
            DateTime currentDateTime,
            LogUserIdentification logUserIdentification,
            OrcidImportStatistics statistics)
        {
            DimFieldDisplaySetting dimFieldDisplaySettingsOrcidPublication =
                dimUserProfile.DimFieldDisplaySettings.FirstOrDefault(dfdsPublication => dfdsPublication.FieldIdentifier == Constants.FieldIdentifiers.ACTIVITY_PUBLICATION_PROFILE_ONLY);
            // Check if FactFieldValues contains entry, which points to ORCID put code value in DimProfileOnlyPublication
            int? putCode = orcidPublication.PutCode?.Value;
            string putCodeValue = orcidPublication.PutCode?.Value.ToString() ?? string.Empty;
            List<FactFieldValue> matchingPublications =
                dimUserProfile.FactFieldValues.Where(ffv =>
                    ffv.DimFieldDisplaySettings == dimFieldDisplaySettingsOrcidPublication &&
                    ffv.DimPidIdOrcidPutCode > 0 &&
                    ffv.DimPidIdOrcidPutCodeNavigation.PidContent == putCodeValue).ToList();
            FactFieldValue factFieldValuesPublication = matchingPublications.FirstOrDefault();

            if (factFieldValuesPublication != null)
            {
                if (putCode > 0 &&
                    publicationPutCodeCounts[putCode.Value] == 1 &&
                    matchingPublications.Count == 1 &&
                    IsOrcidTimestampUnchanged(factFieldValuesPublication, orcidPublication.LastModifiedDate))
                {
                    orcidImportHelper.dimProfileOnlyPublicationIds.Add(factFieldValuesPublication.DimProfileOnlyPublicationId);
                    statistics.TrackItem(factFieldValuesPublication);
                    return;
                }

                // Update existing DimProfileOnlyPublication
                DimProfileOnlyPublication dimProfileOnlyPublication = factFieldValuesPublication.DimProfileOnlyPublication;
                dimProfileOnlyPublication.OrcidWorkType = orcidPublication.Type;
                dimProfileOnlyPublication.PublicationName = orcidPublication.PublicationName;
                dimProfileOnlyPublication.PublicationYear = orcidPublication.PublicationYear;
                dimProfileOnlyPublication.DoiHandle = orcidPublication.Doi;
                dimProfileOnlyPublication.Modified = currentDateTime;
                // Update existing FactFieldValue
                SetOrcidTimestamps(factFieldValuesPublication, orcidPublication.CreatedDate, orcidPublication.LastModifiedDate, currentDateTime);
                // Mark as processed
                orcidImportHelper.dimProfileOnlyPublicationIds.Add(factFieldValuesPublication.DimProfileOnlyPublicationId);
            }
            else
            {
                // Create new DimProfileOnlyPublication
                DimProfileOnlyPublication dimProfileOnlyPublication = _userProfileService.GetEmptyDimProfileOnlyPublication();
                dimProfileOnlyPublication.OrcidWorkType = orcidPublication.Type;
                dimProfileOnlyPublication.PublicationName = orcidPublication.PublicationName;
                dimProfileOnlyPublication.PublicationYear = orcidPublication.PublicationYear;
                dimProfileOnlyPublication.DoiHandle = orcidPublication.Doi;
                dimProfileOnlyPublication.SourceId = Constants.SourceIdentifiers.PROFILE_API;
                dimProfileOnlyPublication.DimRegisteredDataSourceId = orcidRegisteredDataSourceId;
                dimProfileOnlyPublication.Created = currentDateTime;
                _ttvContext.DimProfileOnlyPublications.Add(dimProfileOnlyPublication);

                // Add publication's ORCID put code into DimPid
                DimPid dimPidOrcidPutCodePublication = _userProfileService.GetEmptyDimPid();
                dimPidOrcidPutCodePublication.PidContent = orcidPublication.PutCode.GetDbValue();
                dimPidOrcidPutCodePublication.PidType = Constants.PidTypes.ORCID_PUT_CODE;
                dimPidOrcidPutCodePublication.DimKnownPersonId = dimUserProfile.DimKnownPersonId;
                dimPidOrcidPutCodePublication.SourceId = Constants.SourceIdentifiers.PROFILE_API;
                _ttvContext.DimPids.Add(dimPidOrcidPutCodePublication);

                // Create FactFieldValues for orcid publication
                factFieldValuesPublication = _userProfileService.GetEmptyFactFieldValue();
                factFieldValuesPublication.DimUserProfile = dimUserProfile;
                factFieldValuesPublication.DimFieldDisplaySettings = dimFieldDisplaySettingsOrcidPublication;
                factFieldValuesPublication.DimRegisteredDataSourceId = orcidRegisteredDataSourceId;
                factFieldValuesPublication.DimProfileOnlyPublication = dimProfileOnlyPublication;
                factFieldValuesPublication.DimPidIdOrcidPutCodeNavigation = dimPidOrcidPutCodePublication;
                SetOrcidTimestamps(factFieldValuesPublication, orcidPublication.CreatedDate, orcidPublication.LastModifiedDate, currentDateTime, isNew: true);
                factFieldValuesPublication.Show = _userProfileService.SetFactFieldValuesShow(dimUserProfile, Constants.FieldIdentifiers.ACTIVITY_PUBLICATION_PROFILE_ONLY, logUserIdentification);
                _ttvContext.FactFieldValues.Add(factFieldValuesPublication);
            }
            statistics.TrackItem(factFieldValuesPublication);
        }

        private void ImportOrcidDataset(
            DimUserProfile dimUserProfile,
            OrcidDataset orcidDataset,
            Dictionary<int, int> datasetPutCodeCounts,
            OrcidImportHelper orcidImportHelper,
            int orcidRegisteredDataSourceId,
            DateTime currentDateTime,
            LogUserIdentification logUserIdentification,
            OrcidImportStatistics statistics)
        {
            DimFieldDisplaySetting dimFieldDisplaySettingsProfileOnlyDataset =
                dimUserProfile.DimFieldDisplaySettings.FirstOrDefault(dfdsDataset => dfdsDataset.FieldIdentifier == Constants.FieldIdentifiers.ACTIVITY_RESEARCH_DATASET);
            // Check if FactFieldValues contains entry, which points to ORCID put code value in DimProfileOnlyDataset
            int? putCode = orcidDataset.PutCode?.Value;
            string putCodeValue = orcidDataset.PutCode?.Value.ToString() ?? string.Empty;
            List<FactFieldValue> matchingDatasets =
                dimUserProfile.FactFieldValues.Where(ffv =>
                    ffv.DimFieldDisplaySettings == dimFieldDisplaySettingsProfileOnlyDataset &&
                    ffv.DimPidIdOrcidPutCode > 0 &&
                    ffv.DimPidIdOrcidPutCodeNavigation.PidContent == putCodeValue).ToList();
            FactFieldValue factFieldValuesProfileOnlyDataset = matchingDatasets.FirstOrDefault();

            if (factFieldValuesProfileOnlyDataset != null &&
                putCode > 0 &&
                datasetPutCodeCounts[putCode.Value] == 1 &&
                matchingDatasets.Count == 1 &&
                IsOrcidTimestampUnchanged(factFieldValuesProfileOnlyDataset, orcidDataset.LastModifiedDate))
            {
                orcidImportHelper.dimProfileOnlyDatasetIds.Add(factFieldValuesProfileOnlyDataset.DimProfileOnlyDatasetId);
                statistics.TrackItem(factFieldValuesProfileOnlyDataset);
                return;
            }

            DateTime? datasetCreated;
            // Data set created
            if (orcidDataset.DatasetDate.Year == 0)
            {
                datasetCreated = null;
            }
            else
            {
                int datasetYear = orcidDataset.DatasetDate.Year;
                int datasetMonth = (orcidDataset.DatasetDate.Month > 0 ? orcidDataset.DatasetDate.Month : 1);
                int datasetDay = (orcidDataset.DatasetDate.Day > 0 ? orcidDataset.DatasetDate.Day : 1);
                datasetCreated = new DateTime(year: datasetYear, month: datasetMonth, day: datasetDay);
            }

            if (factFieldValuesProfileOnlyDataset != null)
            {
                // Update existing DimProfileOnlyDataset
                DimProfileOnlyDataset dimProfileOnlyDataset = factFieldValuesProfileOnlyDataset.DimProfileOnlyDataset;
                dimProfileOnlyDataset.OrcidWorkType = orcidDataset.Type;
                dimProfileOnlyDataset.NameEn = orcidDataset.DatasetName;
                dimProfileOnlyDataset.DatasetCreated = datasetCreated;
                dimProfileOnlyDataset.Modified = currentDateTime;
                // Update existing FactFieldValue
                SetOrcidTimestamps(factFieldValuesProfileOnlyDataset, orcidDataset.CreatedDate, orcidDataset.LastModifiedDate, currentDateTime);
                // Related DimWebLink
                if (!string.IsNullOrWhiteSpace(orcidDataset.Url))
                {
                    // URL exists, add or update DimWebLink
                    if (dimProfileOnlyDataset.DimWebLinks.Count() == 0)
                    {
                        // Add DimWebLink
                        DimWebLink datasetWebLink = GetDimWebLink(
                            url: orcidDataset.Url,
                            currentDateTime: currentDateTime,
                            dimKnownPerson: dimUserProfile.DimKnownPerson,
                            dimProfileOnlyDataset: dimProfileOnlyDataset
                        );
                        _ttvContext.DimWebLinks.Add(datasetWebLink);
                        dimProfileOnlyDataset.DimWebLinks.Add(datasetWebLink);
                    }
                    else
                    {
                        // Update DimWebLink
                        DimWebLink datasetWebLink = dimProfileOnlyDataset.DimWebLinks.First();
                        datasetWebLink.Url = TruncateUrl(orcidDataset.Url);
                        datasetWebLink.Modified = currentDateTime;
                    }
                }
                else
                {
                    // URL does not exist, delete DimWebLink
                    if (dimProfileOnlyDataset.DimWebLinks.Count() > 0)
                    {
                        _ttvContext.DimWebLinks.Remove(dimProfileOnlyDataset.DimWebLinks.First());
                    }
                }
                // Mark as processed
                orcidImportHelper.dimProfileOnlyDatasetIds.Add(factFieldValuesProfileOnlyDataset.DimProfileOnlyDatasetId);
            }
            else
            {
                // Create new DimProfileOnlyDataset
                DimProfileOnlyDataset dimProfileOnlyDataset = _userProfileService.GetEmptyDimProfileOnlyDataset();
                dimProfileOnlyDataset.OrcidWorkType = orcidDataset.Type;
                dimProfileOnlyDataset.NameEn = orcidDataset.DatasetName;
                dimProfileOnlyDataset.DatasetCreated = datasetCreated;
                dimProfileOnlyDataset.SourceId = Constants.SourceIdentifiers.PROFILE_API;
                dimProfileOnlyDataset.DimRegisteredDataSourceId = orcidRegisteredDataSourceId;
                dimProfileOnlyDataset.Created = currentDateTime;
                // Add related DimWebLink
                if (!string.IsNullOrWhiteSpace(orcidDataset.Url))
                {
                    DimWebLink datasetWebLink = GetDimWebLink(
                        url: orcidDataset.Url,
                        currentDateTime: currentDateTime,
                        dimKnownPerson: dimUserProfile.DimKnownPerson,
                        dimProfileOnlyDataset: dimProfileOnlyDataset
                    );
                    _ttvContext.DimWebLinks.Add(datasetWebLink);
                    dimProfileOnlyDataset.DimWebLinks.Add(datasetWebLink);
                }
                _ttvContext.DimProfileOnlyDatasets.Add(dimProfileOnlyDataset);

                // Add dataset's ORCID put code into DimPid
                DimPid dimPidOrcidPutCodeDataset = _userProfileService.GetEmptyDimPid();
                dimPidOrcidPutCodeDataset.PidContent = orcidDataset.PutCode.GetDbValue();
                dimPidOrcidPutCodeDataset.PidType = Constants.PidTypes.ORCID_PUT_CODE;
                dimPidOrcidPutCodeDataset.DimKnownPersonId = dimUserProfile.DimKnownPersonId;
                dimPidOrcidPutCodeDataset.SourceId = Constants.SourceIdentifiers.PROFILE_API;
                _ttvContext.DimPids.Add(dimPidOrcidPutCodeDataset);

                // Create FactFieldValues for ORCID dataset
                factFieldValuesProfileOnlyDataset = _userProfileService.GetEmptyFactFieldValue();
                factFieldValuesProfileOnlyDataset.DimUserProfile = dimUserProfile;
                factFieldValuesProfileOnlyDataset.DimFieldDisplaySettings = dimFieldDisplaySettingsProfileOnlyDataset;
                factFieldValuesProfileOnlyDataset.DimRegisteredDataSourceId = orcidRegisteredDataSourceId;
                factFieldValuesProfileOnlyDataset.DimProfileOnlyDataset = dimProfileOnlyDataset;
                factFieldValuesProfileOnlyDataset.DimPidIdOrcidPutCodeNavigation = dimPidOrcidPutCodeDataset;
                SetOrcidTimestamps(factFieldValuesProfileOnlyDataset, orcidDataset.CreatedDate, orcidDataset.LastModifiedDate, currentDateTime, isNew: true);
                factFieldValuesProfileOnlyDataset.Show = _userProfileService.SetFactFieldValuesShow(dimUserProfile, Constants.FieldIdentifiers.ACTIVITY_RESEARCH_DATASET, logUserIdentification);
                _ttvContext.FactFieldValues.Add(factFieldValuesProfileOnlyDataset);
            }
            statistics.TrackItem(factFieldValuesProfileOnlyDataset);
        }



        /*
         * Import additional data by making ORCID API requests to item specific endpoints.
         * The main ORCID record contains most of the required data, but for some items
         * additional info must be requested separately. Main ORCID record indicates detail
         * path, which is used to fetch the details.
         *
         * Implemented for:
         *   - fundings
         */
        public async Task<OrcidImportStatistics> ImportAdditionalData(List<FactFieldValue> factFieldValues, String orcidAccessToken, LogUserIdentification logUserIdentification, bool useOrcidPublicApi=false)
        {
            OrcidImportStatistics statistics = new();
            foreach (FactFieldValue ffv in factFieldValues)
            {
                if (ffv.DimProfileOnlyFundingDecisionId > 0)
                {
                    string result = "";
                    if (useOrcidPublicApi)
                    {
                        result = await _orcidApiService.GetDataFromPublicApi(path: ffv.DimProfileOnlyFundingDecision.SourceDescription, orcidAccessToken: orcidAccessToken);
                    }
                    else
                    {
                        result = await _orcidApiService.GetDataFromMemberApi(path: ffv.DimProfileOnlyFundingDecision.SourceDescription, orcidAccessToken: orcidAccessToken);
                    }
                    try
                    {
                        OrcidFunding orcidFunding = _orcidJsonParserService.GetFundingDetail(fundingDetailJson: result);
                        ffv.DimProfileOnlyFundingDecision.OrcidWorkType = orcidFunding.Type;
                        ffv.DimProfileOnlyFundingDecision.NameEn = orcidFunding.Name;
                        ffv.DimProfileOnlyFundingDecision.DescriptionEn = orcidFunding.Description;
                        ffv.DimProfileOnlyFundingDecision.AmountInFundingDecisionCurrency =
                            _utilityService.StringToNullableDecimal(orcidFunding.Amount);
                        ffv.DimProfileOnlyFundingDecision.FundingDecisionCurrencyAbbreviation = orcidFunding.CurrencyCode;

                        // Set EUR value
                        if (orcidFunding.CurrencyCode == "EUR" && ffv.DimProfileOnlyFundingDecision.AmountInFundingDecisionCurrency != null)
                        {
                            ffv.DimProfileOnlyFundingDecision.AmountInEur = (decimal)ffv.DimProfileOnlyFundingDecision.AmountInFundingDecisionCurrency;
                        }
                        statistics.TrackItem(ffv);
                    }
                    catch (Exception ex)
                    {
                        statistics.TrackFailedItem();
                        _logger.LogError(
                            LogContent.MESSAGE_TEMPLATE,
                            logUserIdentification,
                            new LogApiInfo(
                                action: LogContent.Action.ORCID_RECORD_PARSE,
                                state: LogContent.ActionState.IN_PROGRESS,
                                error: true,
                                message: ex.ToString()));
                    }
                }
            }

            return statistics;
        }
    }
}