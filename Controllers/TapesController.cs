using Amazon.S3;
using Amazon.S3.Model;
using DadsTapesApi.Models;
using DadsTapesApi.Services;
using Microsoft.AspNetCore.Mvc;

namespace DadsTapesApi
{
  [Route("api/v2/tapes")]
  [ApiController]
  public class TapesController : ControllerBase
  {
    private readonly TapeService _tapeService;
    private readonly IAmazonS3 _s3Client;

    private IConfiguration Configuration;

    public TapesController(IConfiguration _configuration, TapeService service, IAmazonS3 s3Client)
    {
      _s3Client = s3Client;
      _tapeService = service;
      Configuration = _configuration;
    }
    // GET: api/tapes
    [HttpGet]
    public async Task<ActionResult> Get()
    {
      return Ok(await this._tapeService.Get());
    }

    // GET: api/tapes/5
    [HttpGet("{id}")]
    public async Task<ActionResult> Get(string id)
    {
      var tape = await this._tapeService.Get(id);
      if (tape == null)
      {
        return NotFound();
      }
      return Ok(tape);
    }

    // GET: api/tapes/string-id/audio
    [HttpGet("{id}/audio")]
    public async Task<ActionResult> GetVideo(string id)
    {
      var tape = await this._tapeService.Get(id);
      
      // Parse the tape length to determine expiration time
      // Length is stored as TimeSpan string (e.g., "00:45:30")
      double expirationMinutes = 10; // Default to 10 minutes
      if (!string.IsNullOrEmpty(tape.Length) && TimeSpan.TryParse(tape.Length, out var duration))
      {
        // Set expiration to the duration of the tape plus a 2-hour buffer,
        // so long pauses (e.g. while casting to a TV) don't break seeking
        expirationMinutes = duration.TotalMinutes + 120;
        // Cap at 7 days (AWS S3 max for presigned URLs)
        if (expirationMinutes > 10080) // 7 days in minutes
        {
          expirationMinutes = 10080;
        }
      }
      
      var urlRequest = new GetPreSignedUrlRequest()
      {
        BucketName = Configuration["AWS:BUCKET"],
        Key = tape.AwsKey,
        Expires = DateTime.UtcNow.AddMinutes(expirationMinutes),
      };
      return Ok(new { id, AudioUrl = _s3Client.GetPreSignedURL(urlRequest) });
    }

    [HttpGet("{id}/image")]
    public async Task<ActionResult> GetImage(string id)
    {
      Console.WriteLine(id);
      var tape = await this._tapeService.Get(id);
      var request = new GetObjectRequest { BucketName = Configuration["AWS:BUCKET"], Key = tape.AwsImageKey };
      var response = await this._s3Client.GetObjectAsync(request);
      return new FileStreamResult(response.ResponseStream, "image/jpeg") { FileDownloadName = tape.AwsImageKey };
    }


    // POST: api/tapes
    [HttpPost]
    public async Task<ActionResult> Post(Tape tape)
    {
      tape.Id = String.Empty;
      return Ok(await this._tapeService.Insert(tape));
    }

    public class TagViewModel{
      public string Tag { get; set; }
    }

    [HttpPost("{id}/tag")]
    public async Task<ActionResult> AddTag(string id,[FromBody] TagViewModel vm){
      var tape = await this._tapeService.Get(id);
      if(tape == null ){
        return NotFound();
      }
      if (tape.Tags == null){
        tape.Tags = new List<String>();
      }
      tape.Tags.Add(vm.Tag);
      await this._tapeService.Update(tape);
      return Ok(new {id, vm, tape});
    }

    public class AudioTimeStampViewModel{
      public string Description { get; set; }
      public string TimeStamp { get; set; }
    }

    [HttpPost("{id}/timestamps")]
    public async Task<ActionResult> AddTimeStamp(string id, [FromBody] AudioTimeStampViewModel timeStampViewModel)
    {
      if (timeStampViewModel == null || 
        String.IsNullOrEmpty(timeStampViewModel.Description) || 
        String.IsNullOrEmpty(timeStampViewModel.TimeStamp))
      {
        return BadRequest();
      }

      var tape = await this._tapeService.Get(id);
      if (tape == null)
      {
        return NotFound();
      }
      if (tape.AudioTimeStamps == null)
      {
        tape.AudioTimeStamps = new List<AudioTimeStamp>();
      }
      tape.AudioTimeStamps.Add(new AudioTimeStamp { 
        Description = timeStampViewModel.Description, 
        TimeStamp = timeStampViewModel.TimeStamp 
      });
      await this._tapeService.Update(tape);
      return Ok(new { id, timeStampViewModel, tape });
    }

  }
}
